using Moq;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Reports;
using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Application.Reports;

public class GetStockReportHandlerTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    private readonly Mock<IReplenishmentReader> reader = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>With a manual demand of 1 a day and a lead time of 10 days, the reorder point is 10.</summary>
    private static ProductAvailability Stock(string sku, decimal unitCost, int onHand, int reserved = 0) =>
        new(Product.Create(Sku.Create(sku), $"Product {sku}", unitCost, 10, manualDailyDemand: 1m), onHand, reserved);

    private async Task<StockReportResponse> GetAsync(
        IReadOnlyList<ProductAvailability> products,
        IReadOnlyList<ProductSalesHistory>? sales = null)
    {
        reader.Setup(r => r.ListProductsAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(products);
        reader
            .Setup(r => r.ListSalesAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sales ?? []);
        var clock = new FixedTimeProvider(new DateTimeOffset(Today, new TimeOnly(10, 30), TimeSpan.Zero));

        return await new GetStockReportHandler(reader.Object, ReplenishmentParameters.Default, clock)
            .HandleAsync(new GetStockReportQuery(), Ct);
    }

    [Fact]
    public async Task GetStock_ShouldSumTheOnHandBalanceWithTheReservedUnits()
    {
        // 100 × 1.25 + 4 × 50 = 325, even with all of the second one reserved.
        var report = await GetAsync([Stock("P-001", 1.25m, onHand: 100, reserved: 30), Stock("P-002", 50m, onHand: 4, reserved: 4)]);

        report.StockValue.ShouldBe(325m);
        report.ProductCount.ShouldBe(2);
    }

    [Fact]
    public async Task GetStock_ShouldCountTheStatusesByTheAvailableBalance()
    {
        var report = await GetAsync(
        [
            Stock("P-001", 1m, onHand: 0),
            Stock("P-002", 1m, onHand: 20, reserved: 20),
            Stock("P-003", 1m, onHand: 10),
            Stock("P-004", 1m, onHand: 20, reserved: 15),
            Stock("P-005", 1m, onHand: 1),
            Stock("P-006", 1m, onHand: 11),
        ]);

        (report.ProductCount, report.StockoutCount, report.AttentionCount).ShouldBe((6, 2, 3));
    }

    [Fact]
    public async Task GetStock_ShouldUseTheSalesHistoryLikeTheReplenishmentList()
    {
        // 90 days selling 20 a day: the reorder point is 200, and not the 10 of the manual demand.
        var stock = Stock("P-001", 1m, onHand: 150);
        var sales = Enumerable.Range(1, 90).Select(day => new DailySales(Today.AddDays(-day), 20)).ToList();

        var report = await GetAsync([stock], [new ProductSalesHistory(stock.Product.Id, Today.AddDays(-200), sales)]);

        report.AttentionCount.ShouldBe(1);
    }

    [Fact]
    public async Task GetStock_AboveTheIntRange_ShouldNotOverflow()
    {
        var report = await GetAsync([Stock("P-001", 1000m, onHand: int.MaxValue), Stock("P-002", 1000m, onHand: int.MaxValue)]);

        report.StockValue.ShouldBe(4_294_967_294_000m);
    }

    [Fact]
    public async Task GetStock_WithoutProducts_ShouldBeAllZeros() =>
        (await GetAsync([])).ShouldBe(new StockReportResponse());
}
