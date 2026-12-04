using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Reports;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Application.Replenishment;

public class RecalculateReplenishmentHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 2);

    private readonly List<ProductAvailability> _products = [];
    private readonly List<ProductSalesHistory> _sales = [];
    private readonly List<ProductSales> _yearOfSales = [];
    private readonly Dictionary<Guid, PurchaseHistory> _history = [];
    private readonly List<ProductIndicators> _stored = [];
    private readonly List<PurchaseSuggestion> _suggestions = [];
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private Action _afterReadingBalances = () => { };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The example of the vision with manual demand, so without deviation: reorder point 90, quantity 276.</summary>
    private Product AddProduct(string sku, int available, decimal? manualDailyDemand = 10m, decimal consumptionValue = 0)
    {
        var product = Product.Create(Sku.Create(sku), $"Product {sku}", 20m, 9, packMultiple: 12, manualDailyDemand: manualDailyDemand);
        _products.Add(new ProductAvailability(product, available, Reserved: 0));
        _yearOfSales.Add(new ProductSales(product.Id, sku, product.Name, product.UnitCost, 0, consumptionValue));
        return product;
    }

    private async Task<RecalculationResult> RecalculateAsync(DateTimeOffset? now = null)
    {
        var replenishment = new Mock<IReplenishmentReader>();
        replenishment.Setup(r => r.ListProductsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(_products).Callback(() => _afterReadingBalances());
        replenishment
            .Setup(r => r.ListSalesAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(_sales);
        var abc = new Mock<IAbcReportReader>();
        abc.Setup(r => r.ListSalesAsync(new DateOnly(2025, 12, 3), Today, It.IsAny<CancellationToken>())).ReturnsAsync(_yearOfSales);
        var suggestions = new Mock<IPurchaseSuggestionRepository>();
        suggestions.Setup(r => r.ListHistoryAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => new Dictionary<Guid, PurchaseHistory>(_history));
        suggestions.Setup(r => r.Add(It.IsAny<PurchaseSuggestion>())).Callback<PurchaseSuggestion>(_suggestions.Add);
        var indicators = new Mock<IProductIndicatorsRepository>();
        indicators
            .Setup(r => r.ListForUpdateAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _stored.ToDictionary(item => item.ProductId));
        indicators.Setup(r => r.Add(It.IsAny<ProductIndicators>())).Callback<ProductIndicators>(_stored.Add);

        return await new RecalculateReplenishmentHandler(
                replenishment.Object,
                abc.Object,
                indicators.Object,
                suggestions.Object,
                _unitOfWork.Object,
                ReplenishmentParameters.Default,
                new FixedTimeProvider(now ?? Now))
            .HandleAsync(new RecalculateReplenishmentCommand(), Ct);
    }

    [Fact]
    public async Task Recalculate_ShouldStoreTheNumbersOfTheProductVision()
    {
        var product = AddProduct("PAR-M8-50", available: 111, manualDailyDemand: 999m, consumptionValue: 100m);

        // 33 days: 4 of 18 units, 4 of 2 and 25 of 10. Average = 330 / 33 = 10 and σd = √(8 × 8² / 32) = 4.
        var days = Enumerable.Range(1, 33).Select(day => new DailySales(Today.AddDays(-day), day <= 4 ? 18 : day <= 8 ? 2 : 10));
        _sales.Add(new ProductSalesHistory(product.Id, Today.AddDays(-33), [.. days]));

        var result = await RecalculateAsync();

        result.ShouldBe(new RecalculationResult(ProductsCalculated: 1, SuggestionsCreated: 0));
        var stored = _stored.ShouldHaveSingleItem();
        stored.ProductId.ShouldBe(product.Id);
        (stored.AverageDailyDemand, stored.DemandStandardDeviation, stored.DemandSource).ShouldBe((10m, 4m, DemandSource.SalesHistory));
        (stored.SafetyStock, stored.ReorderPoint, stored.EconomicOrderQuantity).ShouldBe((20, 110, 276));
        (stored.AbcClass, stored.CalculatedAt).ShouldBe((AbcClass.A, Now));
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Recalculate_ShouldClassifyOverAllTheProductsOfTheCompany()
    {
        var a = AddProduct("P-A", available: 1000, consumptionValue: 80m);
        var b = AddProduct("P-B", available: 1000, consumptionValue: 15m);
        var c = AddProduct("P-C", available: 1000, consumptionValue: 5m);

        await RecalculateAsync();

        _stored.ToDictionary(item => item.ProductId, item => item.AbcClass)
            .ShouldBe(new Dictionary<Guid, AbcClass> { [a.Id] = AbcClass.A, [b.Id] = AbcClass.B, [c.Id] = AbcClass.C }, ignoreOrder: true);
    }

    [Fact]
    public async Task Recalculate_ProductThatTheCurveDidNotSee_ShouldBeClassC()
    {
        // Created between the two queries: it has not sold anything.
        AddProduct("NEW", available: 1000);
        _yearOfSales.Clear();

        await RecalculateAsync();

        _stored.ShouldHaveSingleItem().AbcClass.ShouldBe(AbcClass.C);
    }

    [Theory]
    [InlineData(90)] // at the reorder point, with no movement that crossed it
    [InlineData(0)] // never had stock
    [InlineData(-3)]
    public async Task Recalculate_ProductAtOrBelowTheReorderPoint_ShouldSuggestThePurchase(int available)
    {
        var product = AddProduct("P-001", available);

        (await RecalculateAsync()).SuggestionsCreated.ShouldBe(1);

        var suggestion = _suggestions.ShouldHaveSingleItem();
        suggestion.ProductId.ShouldBe(product.Id);
        (suggestion.Quantity, suggestion.Available, suggestion.ReorderPoint).ShouldBe((276, available, 90));
        (suggestion.Status, suggestion.CreatedAt).ShouldBe((PurchaseSuggestionStatus.Open, Now));
    }

    [Fact]
    public async Task Recalculate_ProductAboveTheReorderPointOrWithoutDemand_ShouldSuggestNothing()
    {
        AddProduct("ABOVE", available: 91);
        AddProduct("NO-DEMAND", available: 0, manualDailyDemand: null);

        (await RecalculateAsync()).ShouldBe(new RecalculationResult(ProductsCalculated: 2, SuggestionsCreated: 0));

        _suggestions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Recalculate_ShouldFollowThePurchaseHistoryOfEachProduct()
    {
        var open = AddProduct("OPEN", available: 0);
        var decided = AddProduct("DECIDED", available: 0);
        var restocked = AddProduct("RESTOCKED", available: 10);
        _history[open.Id] = new PurchaseHistory(HasOpen: true, null, null);
        _history[decided.Id] = new PurchaseHistory(HasOpen: false, Now.AddDays(-2), Now.AddDays(-3));
        _history[restocked.Id] = new PurchaseHistory(HasOpen: false, Now.AddDays(-2), Now.AddDays(-1));

        await RecalculateAsync();

        _suggestions.ShouldHaveSingleItem().ProductId.ShouldBe(restocked.Id);
    }

    [Fact]
    public async Task Recalculate_GoodsThatArriveAfterTheBalancesWereRead_ShouldNotBeSuggestedAgain()
    {
        var product = AddProduct("P-001", available: 10);
        _history[product.Id] = new PurchaseHistory(HasOpen: false, Now.AddDays(-2), Now.AddDays(-3));
        _afterReadingBalances = () => _history[product.Id] = new PurchaseHistory(HasOpen: false, Now.AddDays(-2), Now);

        await RecalculateAsync();

        _suggestions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Recalculate_Again_ShouldUpdateTheSameRows()
    {
        var product = AddProduct("P-001", available: 1000);
        await RecalculateAsync();
        var first = _stored.ShouldHaveSingleItem();

        product.Update("Product", 20m, leadTimeDays: 18, product.ServiceLevel, 12, 10m);
        await RecalculateAsync(Now.AddHours(3));

        _stored.ShouldHaveSingleItem().ShouldBeSameAs(first);
        (first.ReorderPoint, first.CalculatedAt).ShouldBe((180, Now.AddHours(3)));
    }

    [Fact]
    public async Task Recalculate_CompanyWithoutProducts_ShouldDoNothing() =>
        (await RecalculateAsync()).ShouldBe(new RecalculationResult(0, 0));
}
