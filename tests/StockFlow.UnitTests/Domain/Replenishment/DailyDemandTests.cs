using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Domain.Replenishment;

public class DailyDemandTests
{
    private const decimal Tolerance = 0.000001m;
    private static readonly DateOnly Today = new(2026, 12, 2);

    private static DailySales Sale(int daysAgo, int quantity) => new(Today.AddDays(-daysAgo), quantity);

    private static DailyDemand Estimate(int firstSaleDaysAgo, decimal? manual, params DailySales[] sales) =>
        DailyDemand.Estimate(sales, Today.AddDays(-firstSaleDaysAgo), Today, manual);

    // One sale of q units in n days: average = q / n and sample standard deviation = q / √n.
    [Theory]
    [InlineData(36, 18, 0.5, 3)] // 18 / 36 = 0.5 and 18 / √36 = 3 (the population formula would give 2.958)
    [InlineData(49, 98, 2, 14)] // 98 / 49 = 2 and 98 / √49 = 14
    [InlineData(64, 16, 0.25, 2)] // 16 / 64 = 0.25 and 16 / √64 = 2
    public void Estimate_WithOneSale_ShouldMatchHandCalculatedValues(
        int historyDays, int quantity, double expectedAverage, double expectedDeviation)
    {
        var demand = Estimate(historyDays, manual: null, Sale(historyDays, quantity));

        demand.Source.ShouldBe(DemandSource.SalesHistory);
        demand.Average.ShouldBe((decimal)expectedAverage, Tolerance);
        demand.StandardDeviation.ShouldBe((decimal)expectedDeviation, Tolerance);
    }

    [Fact]
    public void Estimate_WithSalesEveryDay_ShouldMatchHandCalculatedValues()
    {
        // 15 days of 4 and 15 days of 6: average = 150 / 30 = 5.
        // Every day is 1 away from the average: variance = 30 × 1² / 29 = 1.034483 and σd = 1.017095.
        var sales = Enumerable.Range(1, 30).Select(day => Sale(day, day % 2 == 0 ? 4 : 6)).ToArray();

        var demand = Estimate(30, manual: null, sales);

        demand.Average.ShouldBe(5m);
        demand.StandardDeviation.ShouldBe(1.017095m, Tolerance);
    }

    [Fact]
    public void Estimate_WithTheSameSalesEveryDay_ShouldHaveZeroDeviation()
    {
        var sales = Enumerable.Range(1, 90).Select(day => Sale(day, 7)).ToArray();

        var demand = Estimate(90, manual: null, sales);

        demand.Average.ShouldBe(7m);
        demand.StandardDeviation.ShouldBe(0m);
    }

    // 45 units on the day of the first sale and 45 yesterday.
    [Theory]
    [InlineData(30, 3)] // 90 units / 30 days
    [InlineData(45, 2)] // 90 units / 45 days
    [InlineData(90, 1)] // 90 units / 90 days: the first day of the window counts
    [InlineData(91, 0.5)] // the first sale is out of the window: 45 units / 90 days
    [InlineData(400, 0.5)]
    public void Estimate_ShouldDivideByTheDaysSinceTheFirstSaleUpTo90(int firstSaleDaysAgo, double expectedAverage)
    {
        var demand = Estimate(firstSaleDaysAgo, manual: 999m, Sale(firstSaleDaysAgo, 45), Sale(1, 45));

        demand.Source.ShouldBe(DemandSource.SalesHistory);
        demand.Average.ShouldBe((decimal)expectedAverage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(29)]
    public void Estimate_WithLessThan30DaysOfHistory_ShouldUseTheManualDemand(int firstSaleDaysAgo)
    {
        var demand = Estimate(firstSaleDaysAgo, manual: 12.5m, Sale(firstSaleDaysAgo, 100));

        demand.Source.ShouldBe(DemandSource.Manual);
        demand.Average.ShouldBe(12.5m);
        demand.StandardDeviation.ShouldBe(0m);
    }

    [Fact]
    public void Estimate_WithLessThan30DaysOfHistoryAndNoManualDemand_ShouldHaveNoSource()
    {
        var demand = Estimate(29, manual: null, Sale(29, 100));

        demand.Source.ShouldBe(DemandSource.None);
        demand.Average.ShouldBe(0m);
        demand.StandardDeviation.ShouldBe(0m);
    }

    [Fact]
    public void Estimate_WithoutAnySale_ShouldUseTheManualDemand()
    {
        var demand = DailyDemand.Estimate([], firstSaleOn: null, Today, manualDailyDemand: 3m);

        demand.Source.ShouldBe(DemandSource.Manual);
        demand.Average.ShouldBe(3m);
    }

    [Fact]
    public void Estimate_WithManualDemandOfZero_ShouldKeepTheManualSource()
    {
        var demand = DailyDemand.Estimate([], firstSaleOn: null, Today, manualDailyDemand: 0m);

        demand.Source.ShouldBe(DemandSource.Manual);
        demand.Average.ShouldBe(0m);
    }

    [Fact]
    public void Estimate_WithoutSalesInTheWindow_ShouldBeZeroFromHistory()
    {
        // It used to sell and stopped: the history says zero, and the manual demand no longer applies.
        var demand = Estimate(200, manual: 10m);

        demand.Source.ShouldBe(DemandSource.SalesHistory);
        demand.Average.ShouldBe(0m);
        demand.StandardDeviation.ShouldBe(0m);
    }

    [Fact]
    public void Estimate_ShouldIgnoreSalesOfTodayAndOutOfTheWindow()
    {
        var demand = Estimate(120, manual: null, Sale(120, 500), Sale(91, 500), Sale(10, 180), Sale(0, 500), Sale(-1, 500));

        demand.Average.ShouldBe(2m); // 180 / 90
    }

    [Fact]
    public void Estimate_ShouldAddUpSalesOfTheSameDay()
    {
        var demand = Estimate(36, manual: null, Sale(36, 10), Sale(36, 8));

        demand.Average.ShouldBe(0.5m); // 18 / 36
        demand.StandardDeviation.ShouldBe(3m, Tolerance); // 18 / √36, as if it were a single sale
    }

    [Fact]
    public void Estimate_WithDailySalesAboveTheIntRange_ShouldNotOverflow()
    {
        // Each movement fits in an int, but the total of a day may not.
        const long Quantity = 90L * int.MaxValue;

        var demand = Estimate(90, manual: null, new DailySales(Today.AddDays(-90), Quantity));

        demand.Average.ShouldBe(int.MaxValue);
    }

    [Fact]
    public void Estimate_WithSaleBeforeTheFirstSaleDate_ShouldThrow()
    {
        Should.Throw<ArgumentException>(() => Estimate(40, manual: null, Sale(41, 1)));
    }

    [Fact]
    public void Estimate_WithSalesButNoFirstSaleDate_ShouldThrow()
    {
        Should.Throw<ArgumentException>(() => DailyDemand.Estimate([Sale(5, 1)], firstSaleOn: null, Today, manualDailyDemand: null));
    }

    [Fact]
    public void Estimate_WithNullSales_ShouldThrow()
    {
        Should.Throw<ArgumentNullException>(() => DailyDemand.Estimate(null!, Today, Today, manualDailyDemand: null));
    }

    [Fact]
    public void Estimate_WithNegativeManualDemand_ShouldThrow()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            DailyDemand.Estimate([], firstSaleOn: null, Today, manualDailyDemand: -1m));
    }

    [Fact]
    public void DailySales_WithNegativeQuantity_ShouldThrow()
    {
        // Sale movements are stored with a negative sign: forgetting to invert it must not go unnoticed.
        Should.Throw<ArgumentOutOfRangeException>(() => Sale(1, -4));
    }
}
