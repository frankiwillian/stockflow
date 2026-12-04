using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Application.Replenishment;

public class ListReplenishmentHandlerTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    private readonly Mock<IReplenishmentReader> reader = new();
    private readonly Mock<IProductIndicatorsRepository> indicators = new();
    private readonly Dictionary<Guid, ProductIndicators> _stored = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>With a manual demand of 1 a day and a lead time of 10 days, the reorder point is 10.</summary>
    private static ProductAvailability Stock(string sku, int available, decimal? manualDailyDemand = 1m) =>
        new(Product.Create(Sku.Create(sku), $"Product {sku}", 20m, 10, manualDailyDemand: manualDailyDemand), available, Reserved: 0);

    private async Task<PagedResult<ReplenishmentResponse>> ListAsync(
        IReadOnlyList<ProductAvailability> products,
        IReadOnlyList<ProductSalesHistory>? sales = null,
        int page = 1,
        int pageSize = 20)
    {
        reader.Setup(r => r.ListProductsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(products);
        reader
            .Setup(r => r.ListSalesAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sales ?? []);
        indicators
            .Setup(r => r.ListAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) =>
                _stored.Where(pair => ids.Contains(pair.Key)).ToDictionary());
        var clock = new FixedTimeProvider(new DateTimeOffset(Today, new TimeOnly(10, 30), TimeSpan.Zero));

        return await new ListReplenishmentHandler(reader.Object, indicators.Object, ReplenishmentParameters.Default, clock)
            .HandleAsync(new ListReplenishmentQuery(page, pageSize), Ct);
    }

    [Fact]
    public async Task ListReplenishment_ShouldMatchTheExampleOfTheProductVision()
    {
        var product = Product.Create(Sku.Create("PAR-M8-50"), "Parafuso", 20m, 9, packMultiple: 12, manualDailyDemand: 999m);

        // 33 days: 4 of 18 units, 4 of 2 and 25 of 10. Average = 330 / 33 = 10 and σd = √(8 × 8² / 32) = 4.
        var sales = Enumerable.Range(1, 33)
            .Select(day => new DailySales(Today.AddDays(-day), day <= 4 ? 18 : day <= 8 ? 2 : 10))
            .ToList();

        var result = await ListAsync(
            [new ProductAvailability(product, 110, Reserved: 0)],
            [new ProductSalesHistory(product.Id, Today.AddDays(-33), sales)]);

        result.Items.ShouldHaveSingleItem().ShouldBe(new ReplenishmentResponse
        {
            ProductId = product.Id,
            Sku = "PAR-M8-50",
            Name = "Parafuso",
            Available = 110,
            SafetyStock = 20,
            ReorderPoint = 110,
            EconomicOrderQuantity = 276,
            Status = ReplenishmentStatus.Attention,
            DemandSource = DemandSource.SalesHistory,
        });
    }

    [Fact]
    public async Task ListReplenishment_ShouldShowTheStoredAbcClassAndKeepTheOtherNumbersOfNow()
    {
        var classified = Stock("P-001", available: 50);
        var calculatedAt = new DateTimeOffset(Today, new TimeOnly(5, 0), TimeSpan.Zero);
        _stored[classified.Product.Id] = ProductIndicators.Create(
            classified.Product.Id,
            DailyDemand.Estimate([], firstSaleOn: null, Today, manualDailyDemand: 999m),
            new ReplenishmentLevels(7, 7, 7),
            AbcClass.B,
            calculatedAt);

        var result = await ListAsync([classified, Stock("P-002", available: 50)]);

        result.Items.Select(item => (item.Sku, item.AbcClass, item.AbcCalculatedAt, item.ReorderPoint)).ShouldBe(
        [
            ("P-001", AbcClass.B, calculatedAt, 10),
            ("P-002", null, null, 10),
        ]);
    }

    [Fact]
    public async Task ListReplenishment_ShouldUseTheManualDemandWithShortHistory()
    {
        var stock = Stock("P-001", available: 11);
        var firstSaleOn = Today.AddDays(-29);

        var result = await ListAsync(
            [stock],
            [new ProductSalesHistory(stock.Product.Id, firstSaleOn, [new DailySales(firstSaleOn, 500)])]);

        var item = result.Items.ShouldHaveSingleItem();
        item.DemandSource.ShouldBe(DemandSource.Manual);
        item.SafetyStock.ShouldBe(0);
        item.ReorderPoint.ShouldBe(10);
        item.Status.ShouldBe(ReplenishmentStatus.Ok);
    }

    [Fact]
    public async Task ListReplenishment_WithoutDemandData_ShouldReturnZeroLevels()
    {
        var result = await ListAsync([Stock("P-001", available: 5, manualDailyDemand: null)]);

        var item = result.Items.ShouldHaveSingleItem();
        item.DemandSource.ShouldBe(DemandSource.None);
        (item.SafetyStock, item.ReorderPoint, item.EconomicOrderQuantity).ShouldBe((0, 0, 0));
        item.Status.ShouldBe(ReplenishmentStatus.Ok);
    }

    [Fact]
    public async Task ListReplenishment_OutOfStockForTheWholeWindow_ShouldBeStockoutWithZeroLevels()
    {
        // It used to sell and ran out: the history says zero demand, which must not hide the stockout.
        var stock = Stock("P-001", available: 0);

        var result = await ListAsync([stock], [new ProductSalesHistory(stock.Product.Id, Today.AddDays(-200), [])]);

        var item = result.Items.ShouldHaveSingleItem();
        item.Status.ShouldBe(ReplenishmentStatus.Stockout);
        item.DemandSource.ShouldBe(DemandSource.SalesHistory);
        (item.SafetyStock, item.ReorderPoint, item.EconomicOrderQuantity).ShouldBe((0, 0, 0));
    }

    [Fact]
    public async Task ListReplenishment_ShouldPutTheMostUrgentFirstThenSku()
    {
        var result = await ListAsync(
        [
            Stock("P-005", 11), Stock("P-002", 10), Stock("P-006", 0), Stock("P-004", 5), Stock("P-001", 50), Stock("P-003", 0),
        ]);

        result.Items.Select(item => (item.Sku, item.Status)).ShouldBe(
        [
            ("P-003", ReplenishmentStatus.Stockout),
            ("P-006", ReplenishmentStatus.Stockout),
            ("P-002", ReplenishmentStatus.Attention),
            ("P-004", ReplenishmentStatus.Attention),
            ("P-001", ReplenishmentStatus.Ok),
            ("P-005", ReplenishmentStatus.Ok),
        ]);
    }

    [Fact]
    public async Task ListReplenishment_ShouldPageAfterSorting()
    {
        var result = await ListAsync([Stock("P-001", 50), Stock("P-002", 10), Stock("P-003", 0)], page: 2, pageSize: 1);

        result.Items.ShouldHaveSingleItem().Sku.ShouldBe("P-002");
        (result.Page, result.PageSize, result.TotalCount).ShouldBe((2, 1, 3));
    }

    [Fact]
    public async Task ListReplenishment_ShouldAskForThe90DaysUntilYesterday()
    {
        await ListAsync([]);

        reader.Verify(
            r => r.ListSalesAsync(new DateOnly(2026, 9, 3), new DateOnly(2026, 12, 1), null, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
