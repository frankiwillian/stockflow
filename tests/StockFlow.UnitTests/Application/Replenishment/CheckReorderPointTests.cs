using Moq;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Application.Replenishment;

public class CheckReorderPointTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 30, 0, TimeSpan.Zero);

    private readonly Mock<IReplenishmentReader> reader = new();
    private readonly RecordingOutbox outbox = new();
    private readonly Mock<IPurchaseSuggestionRepository> suggestions = new();
    private readonly List<Guid> _suggestedAfterTheChange = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The example of the vision with manual demand, so without deviation: reorder point 90, quantity 276.</summary>
    private static Product NewProduct(string sku, decimal? manualDailyDemand = 10m) =>
        Product.Create(Sku.Create(sku), $"Product {sku}", 20m, 9, packMultiple: 12, manualDailyDemand: manualDailyDemand);

    private int? _availableNow;

    /// <summary>The balance of now is the one of the event, unless the test sets <see cref="_availableNow"/>.</summary>
    private Task ConsumeAsync(IReadOnlyList<Product> products, params StockLevelChange[] changes)
    {
        reader
            .Setup(r => r.ListProductsAsync(It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid>? ids, CancellationToken _) =>
                [.. products.Where(p => ids!.Contains(p.Id)).Select(p => new ProductAvailability(p, _availableNow ?? changes.Single(c => c.ProductId == p.Id).AvailableAfter, Reserved: 0))]);
        reader
            .Setup(r => r.ListSalesAsync(
                It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        suggestions
            .Setup(r => r.ListSuggestedAfterAsync(It.IsAny<IReadOnlyCollection<Guid>>(), Now.AddSeconds(-2), It.IsAny<CancellationToken>()))
            .ReturnsAsync(_suggestedAfterTheChange);

        return new CheckReorderPoint(reader.Object, suggestions.Object, outbox, ReplenishmentParameters.Default, new FixedTimeProvider(Now))
            .ConsumeAsync(new StockLevelChanged(Guid.CreateVersion7(), Now.AddSeconds(-2), changes), Ct);
    }

    [Fact]
    public async Task Crossing_ShouldPublishTheNumbersOfThePurchase()
    {
        var product = NewProduct("P-001");

        await ConsumeAsync([product], new StockLevelChange(product.Id, 93, 90));

        var below = outbox.Events.ShouldHaveSingleItem().ShouldBeOfType<StockBelowReorderPoint>();
        below.EventId.ShouldNotBe(Guid.Empty);
        below.OccurredAt.ShouldBe(Now);
        below.ProductId.ShouldBe(product.Id);
        (below.Available, below.ReorderPoint, below.EconomicOrderQuantity).ShouldBe((90, 90, 276));
    }

    [Theory]
    [InlineData(93, 91)] // still above
    [InlineData(90, 80)] // was already there
    [InlineData(0, 100)] // the arrival was enough
    public async Task NotTimeToBuy_ShouldPublishNothing(int before, int after)
    {
        var product = NewProduct("P-001");

        await ConsumeAsync([product], new StockLevelChange(product.Id, before, after));

        outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task WithoutDemand_ShouldPublishNothing()
    {
        var product = NewProduct("P-001", manualDailyDemand: null);

        await ConsumeAsync([product], new StockLevelChange(product.Id, 5, 0));

        outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task SeveralProducts_ShouldPublishOneEventForEachToBuy()
    {
        var crossed = NewProduct("P-001");
        var above = NewProduct("P-002");
        var alsoCrossed = NewProduct("P-003");

        await ConsumeAsync(
            [crossed, above, alsoCrossed],
            new StockLevelChange(crossed.Id, 100, 50),
            new StockLevelChange(above.Id, 500, 400),
            new StockLevelChange(alsoCrossed.Id, 91, 0));

        outbox.Events.Cast<StockBelowReorderPoint>().Select(e => (e.ProductId, e.Available))
            .ShouldBe([(crossed.Id, 50), (alsoCrossed.Id, 0)], ignoreOrder: true);
    }

    [Fact]
    public async Task ShouldReadOnlyTheProductsOfTheEvent()
    {
        var product = NewProduct("P-001");

        await ConsumeAsync([product], new StockLevelChange(product.Id, 93, 90));

        reader.Verify(r => r.ListProductsAsync(It.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == product.Id), Ct), Times.Once);
        reader.Verify(
            r => r.ListSalesAsync(
                new DateOnly(2026, 9, 3), new DateOnly(2026, 12, 1), It.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == product.Id), Ct),
            Times.Once);
    }

    [Theory]
    [InlineData(91, false)] // goods arrived before the event did
    [InlineData(90, true)]
    [InlineData(40, true)]
    public async Task LateEvent_ShouldPublishOnlyIfTheBalanceIsStillLow(int availableNow, bool published)
    {
        var product = NewProduct("P-001");
        _availableNow = availableNow;

        await ConsumeAsync([product], new StockLevelChange(product.Id, 100, 80));

        // The balance that crossed, even when it fell more since then.
        outbox.Events.Cast<StockBelowReorderPoint>().Select(e => e.Available).ShouldBe(published ? [80] : []);
    }

    [Fact]
    public async Task EventOlderThanASuggestionOfTheProduct_ShouldPublishNothing()
    {
        var suggested = NewProduct("P-001");
        var other = NewProduct("P-002");
        _suggestedAfterTheChange.Add(suggested.Id);

        await ConsumeAsync([suggested, other], new StockLevelChange(suggested.Id, 100, 80), new StockLevelChange(other.Id, 100, 80));

        outbox.Events.ShouldHaveSingleItem().ShouldBeOfType<StockBelowReorderPoint>().ProductId.ShouldBe(other.Id);
    }

    [Fact]
    public async Task FallAfterTheReorderPointWentOverTheBalance_ShouldPublishNothing()
    {
        // 85 was fine while the reorder point was 80. It is 90 now, so the sale does not cross it. The nightly job suggests it.
        var product = NewProduct("P-001");

        await ConsumeAsync([product], new StockLevelChange(product.Id, 85, 79));

        outbox.Events.ShouldBeEmpty();
    }
}
