using StockFlow.Domain.Abc;
using StockFlow.Domain.Common;
using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Domain.Replenishment;

public class ProductIndicatorsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 2);
    private static readonly ReplenishmentLevels Levels = new(20, 110, 276);

    private static readonly DailyDemand Demand = DailyDemand.Estimate([], firstSaleOn: null, Today, manualDailyDemand: 10m);

    [Fact]
    public void Create_ShouldKeepTheNumbersAndWhenTheyWereCalculated()
    {
        var productId = Guid.CreateVersion7();

        var indicators = ProductIndicators.Create(productId, Demand, Levels, AbcClass.A, Now);

        indicators.ProductId.ShouldBe(productId);
        (indicators.AverageDailyDemand, indicators.DemandStandardDeviation, indicators.DemandSource).ShouldBe((10m, 0m, DemandSource.Manual));
        (indicators.SafetyStock, indicators.ReorderPoint, indicators.EconomicOrderQuantity).ShouldBe((20, 110, 276));
        indicators.AbcClass.ShouldBe(AbcClass.A);
        indicators.CalculatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Update_ShouldReplaceEveryNumber()
    {
        var indicators = ProductIndicators.Create(Guid.CreateVersion7(), Demand, Levels, AbcClass.A, Now);
        var sales = Enumerable.Range(1, 30).Select(day => new DailySales(Today.AddDays(-day), day <= 15 ? 4 : 2)).ToList();
        var demand = DailyDemand.Estimate(sales, Today.AddDays(-30), Today, manualDailyDemand: null);

        indicators.Update(demand, new ReplenishmentLevels(1, 2, 3), AbcClass.C, Now.AddDays(1));

        indicators.AverageDailyDemand.ShouldBe(3m);
        indicators.DemandStandardDeviation.ShouldBe(demand.StandardDeviation);
        indicators.DemandStandardDeviation.ShouldBeGreaterThan(1m);
        indicators.DemandSource.ShouldBe(DemandSource.SalesHistory);
        (indicators.SafetyStock, indicators.ReorderPoint, indicators.EconomicOrderQuantity).ShouldBe((1, 2, 3));
        indicators.AbcClass.ShouldBe(AbcClass.C);
        indicators.CalculatedAt.ShouldBe(Now.AddDays(1));
    }

    [Fact]
    public void Create_WithoutProduct_ShouldThrow() =>
        Should.Throw<DomainException>(() => ProductIndicators.Create(Guid.Empty, Demand, Levels, AbcClass.A, Now))
            .Code.ShouldBe("product_indicators.invalid_product");
}
