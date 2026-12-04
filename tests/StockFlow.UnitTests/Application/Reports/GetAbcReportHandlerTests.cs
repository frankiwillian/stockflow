using Moq;
using StockFlow.Application.Reports;
using StockFlow.Domain.Abc;

namespace StockFlow.UnitTests.Application.Reports;

public class GetAbcReportHandlerTests
{
    private readonly Mock<IAbcReportReader> reader = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ProductSales Sales(string sku, long quantity, decimal unitCost) =>
        new(Guid.NewGuid(), sku, $"Product {sku}", unitCost, quantity, quantity * unitCost);

    private async Task<AbcReportResponse> GetReportAsync(
        IReadOnlyList<ProductSales> sales, int page = 1, int pageSize = 20, DateTimeOffset? now = null)
    {
        reader
            .Setup(r => r.ListSalesAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(sales);
        var clock = new FixedTimeProvider(now ?? new DateTimeOffset(2026, 12, 2, 10, 30, 0, TimeSpan.Zero));

        return await new GetAbcReportHandler(reader.Object, clock).HandleAsync(new GetAbcReportQuery(page, pageSize), Ct);
    }

    [Theory]
    [InlineData("2026-12-02T10:30:00Z", "2025-12-03", "2026-12-02")]
    [InlineData("2026-12-02T20:59:59-03:00", "2025-12-03", "2026-12-02")]
    [InlineData("2026-12-02T21:00:00-03:00", "2025-12-03", "2026-12-02")] // already December 3 in UTC
    [InlineData("2026-12-02T23:59:59-03:00", "2025-12-03", "2026-12-02")]
    [InlineData("2026-12-03T00:00:00-03:00", "2025-12-04", "2026-12-03")]
    [InlineData("2028-02-29T23:00:00-03:00", "2027-03-01", "2028-02-29")] // 12 months back is February 28, so it starts on March 1
    [InlineData("2029-02-28T23:00:00-03:00", "2028-02-29", "2029-02-28")]
    public async Task GetAbcReport_ShouldCoverTheLast12MonthsIncludingToday(string now, string expectedFrom, string expectedTo)
    {
        var from = DateOnly.Parse(expectedFrom, System.Globalization.CultureInfo.InvariantCulture);
        var to = DateOnly.Parse(expectedTo, System.Globalization.CultureInfo.InvariantCulture);

        var report = await GetReportAsync([], now: DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture));

        report.From.ShouldBe(from);
        report.To.ShouldBe(to);
        reader.Verify(r => r.ListSalesAsync(from, to, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAbcReport_ShouldReturnTheProductsInTheOrderOfTheCurve()
    {
        // Total 800: 600 = 75%, 150 = 18.75% and 50 = 6.25%.
        var small = Sales("P-001", quantity: 50, unitCost: 1m);
        var big = Sales("P-002", quantity: 300, unitCost: 2m);
        var medium = Sales("P-003", quantity: 100, unitCost: 1.5m);

        var report = await GetReportAsync([small, big, medium]);

        report.ConsumptionValue.ShouldBe(800m);
        report.Products.TotalCount.ShouldBe(3);
        report.Products.Items.Select(item => (item.Sku, item.Class, item.Percentage, item.CumulativePercentage)).ShouldBe(
        [
            ("P-002", AbcClass.A, 75m, 75m),
            ("P-003", AbcClass.A, 18.75m, 93.75m),
            ("P-001", AbcClass.B, 6.25m, 100m),
        ]);

        var first = report.Products.Items[0];
        first.ProductId.ShouldBe(big.ProductId);
        first.Name.ShouldBe(big.Name);
        first.QuantitySold.ShouldBe(300);
        first.UnitCost.ShouldBe(2m);
        first.ConsumptionValue.ShouldBe(600m);
    }

    [Fact]
    public async Task GetAbcReport_ShouldRoundThePercentagesToTwoPlaces()
    {
        var report = await GetReportAsync([Sales("P-001", 1, 1m), Sales("P-002", 1, 1m), Sales("P-003", 1, 1m)]);

        report.Products.Items.Select(item => item.Percentage).ShouldBe([33.33m, 33.33m, 33.33m]);
        report.Products.Items.Select(item => item.CumulativePercentage).ShouldBe([33.33m, 66.67m, 100m]);
        report.Classes[0].Percentage.ShouldBe(100m);
    }

    [Fact]
    public async Task GetAbcReport_Summary_ShouldCoverEveryProductAndNotOnlyThePage()
    {
        // Total 100. Before each one: 0 and 60 (A), 85 (B), 95 and 100 (C).
        ProductSales[] sales =
        [
            Sales("P-001", 60, 1m), Sales("P-002", 25, 1m), Sales("P-003", 10, 1m), Sales("P-004", 5, 1m), Sales("P-005", 0, 1m),
        ];

        var report = await GetReportAsync(sales, page: 2, pageSize: 2);

        report.Classes.ShouldBe(
        [
            new AbcClassSummary { Class = AbcClass.A, ProductCount = 2, ConsumptionValue = 85m, Percentage = 85m },
            new AbcClassSummary { Class = AbcClass.B, ProductCount = 1, ConsumptionValue = 10m, Percentage = 10m },
            new AbcClassSummary { Class = AbcClass.C, ProductCount = 2, ConsumptionValue = 5m, Percentage = 5m },
        ]);
        report.Products.Page.ShouldBe(2);
        report.Products.PageSize.ShouldBe(2);
        report.Products.TotalCount.ShouldBe(5);
        report.Products.Items.Select(item => item.Sku).ShouldBe(["P-003", "P-004"]);
    }

    [Fact]
    public async Task GetAbcReport_AfterTheLastPage_ShouldHaveNoItems()
    {
        var report = await GetReportAsync([Sales("P-001", 1, 1m)], page: 2);

        report.Products.Items.ShouldBeEmpty();
        report.Products.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task GetAbcReport_WithoutProducts_ShouldHaveEveryClassAtZero()
    {
        var report = await GetReportAsync([]);

        report.ConsumptionValue.ShouldBe(0m);
        report.Products.Items.ShouldBeEmpty();
        report.Classes.Select(summary => summary.Class).ShouldBe([AbcClass.A, AbcClass.B, AbcClass.C]);
        report.Classes.ShouldAllBe(summary => summary.ProductCount == 0 && summary.ConsumptionValue == 0m && summary.Percentage == 0m);
    }
}
