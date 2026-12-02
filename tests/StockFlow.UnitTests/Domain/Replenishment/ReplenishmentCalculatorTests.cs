using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Domain.Replenishment;

public class ReplenishmentCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);
    private static readonly ReplenishmentParameters Default = ReplenishmentParameters.Default;

    /// <summary>A single sale on the first day of the history: average = quantity / days and σd = quantity / √days.</summary>
    private static DailyDemand OneSale(int historyDays, int quantity)
    {
        var firstSaleOn = Today.AddDays(-historyDays);
        return DailyDemand.Estimate([new DailySales(firstSaleOn, quantity)], firstSaleOn, Today, manualDailyDemand: null);
    }

    // ES = z × σd × √L, rounded up.
    [Theory]
    [InlineData(90, 10, 4, 26)] // 1.28 × 10 × 2 = 25.6
    [InlineData(95, 4, 9, 20)] // 1.65 × 4 × 3 = 19.8
    [InlineData(97.5, 5, 16, 40)] // 1.96 × 5 × 4 = 39.2
    [InlineData(99, 3, 25, 35)] // 2.33 × 3 × 5 = 34.95
    [InlineData(95, 20, 4, 66)] // 1.65 × 20 × 2 = 66 exactly: nothing to round
    [InlineData(95, 4, 2, 10)] // 1.65 × 4 × 1.41421 = 9.334
    [InlineData(95, 10, 1, 17)] // lead time of 1 day: 1.65 × 10 × 1 = 16.5
    [InlineData(95, 0, 30, 0)] // σd = 0: steady demand needs no safety stock
    public void SafetyStock_ShouldMatchHandCalculatedValues(
        double serviceLevel, double deviation, int leadTimeDays, int expected)
    {
        ReplenishmentCalculator
            .SafetyStock(ServiceLevel.FromPercentage((decimal)serviceLevel), (decimal)deviation, leadTimeDays)
            .ShouldBe(expected);
    }

    // PP = d̄ × L + ES, rounded up.
    [Theory]
    [InlineData(10, 9, 20, 110)] // 10 × 9 + 20
    [InlineData(2.5, 3, 4, 12)] // 2.5 × 3 + 4 = 11.5
    [InlineData(7, 1, 17, 24)] // lead time of 1 day: 7 × 1 + 17
    [InlineData(5, 10, 0, 50)] // no safety stock: 5 × 10
    [InlineData(0.01, 1, 0, 1)] // 0.01: any demand needs at least one unit
    [InlineData(0, 10, 0, 0)]
    public void ReorderPoint_ShouldMatchHandCalculatedValues(
        double averageDailyDemand, int leadTimeDays, int safetyStock, int expected)
    {
        ReplenishmentCalculator.ReorderPoint((decimal)averageDailyDemand, leadTimeDays, safetyStock).ShouldBe(expected);
    }

    // EOQ = √(2 × D × S / H), with D = d̄ × 365, S = 50 and H = unit cost × 25%, rounded up to the pack multiple.
    [Theory]
    [InlineData(10, 20, 1, 271)] // √(2 × 3650 × 50 / 5) = √73000 = 270.19
    [InlineData(10, 20, 12, 276)] // 271 → 23 packs of 12
    [InlineData(10, 20, 271, 271)] // exactly one pack
    [InlineData(10, 20, 500, 500)] // less than one pack: one whole pack
    [InlineData(1, 100, 1, 39)] // √(2 × 365 × 50 / 25) = √1460 = 38.21
    [InlineData(2, 29.2, 1, 100)] // √(2 × 730 × 50 / 7.3) = √10000 = 100 exactly: nothing to round
    [InlineData(2, 29.2, 10, 100)] // already a multiple of 10: no extra pack
    [InlineData(2, 29.2, 30, 120)] // 100 → 4 packs of 30
    public void EconomicOrderQuantity_ShouldMatchHandCalculatedValues(
        double averageDailyDemand, double unitCost, int packMultiple, int expected)
    {
        ReplenishmentCalculator
            .EconomicOrderQuantity((decimal)averageDailyDemand, (decimal)unitCost, packMultiple, Default)
            .ShouldBe(expected);
    }

    [Theory]
    [InlineData(200, 0.25, 200)] // √(2 × 730 × 200 / 7.3) = √40000: 4 times the order cost, twice the quantity
    [InlineData(200, 1, 100)] // √(2 × 730 × 200 / 29.2) = √10000
    public void EconomicOrderQuantity_ShouldUseTheGivenParameters(double orderCost, double annualHoldingRate, int expected)
    {
        var parameters = ReplenishmentParameters.Create((decimal)orderCost, (decimal)annualHoldingRate);

        ReplenishmentCalculator.EconomicOrderQuantity(2m, 29.2m, packMultiple: 1, parameters).ShouldBe(expected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void EconomicOrderQuantity_WithZeroDemand_ShouldBeZero(int packMultiple)
    {
        ReplenishmentCalculator.EconomicOrderQuantity(0m, 20m, packMultiple, Default).ShouldBe(0);
    }

    [Fact]
    public void ReorderPoint_WithRepeatingDecimalAverage_ShouldNotAddAUnit()
    {
        // 20 / 30 is stored as 0.666…67, so × 3 days gives 2.000…01. It is 2 units, not 3.
        var demand = OneSale(historyDays: 30, quantity: 20);

        ReplenishmentCalculator.ReorderPoint(demand.Average, leadTimeDays: 3, safetyStock: 0).ShouldBe(2);
    }

    [Fact]
    public void SafetyStock_WithIrrationalFactors_ShouldNotAddAUnit()
    {
        // σd = 1000 / √50 and L = 50: the roots cancel out and ES = 1.65 × 1000 = 1650 exactly.
        var demand = OneSale(historyDays: 50, quantity: 1000);

        ReplenishmentCalculator.SafetyStock(ServiceLevel.Default, demand.StandardDeviation, leadTimeDays: 50).ShouldBe(1650);
    }

    [Fact]
    public void Calculate_ShouldCombineProductDemandAndParameters()
    {
        var product = Product.Create(
            Sku.Create("ABC-123"), "Parafuso", unitCost: 20m, leadTimeDays: 9, ServiceLevel.FromPercentage(95m), packMultiple: 12);
        var demand = OneSale(historyDays: 36, quantity: 18); // d̄ = 0.5 and σd = 3

        var levels = ReplenishmentCalculator.Calculate(product, demand, Default);

        levels.SafetyStock.ShouldBe(15); // 1.65 × 3 × √9 = 14.85
        levels.ReorderPoint.ShouldBe(20); // 0.5 × 9 + 15 = 19.5
        levels.EconomicOrderQuantity.ShouldBe(72); // √(2 × 182.5 × 50 / 5) = 60.42 → 61 → 6 packs of 12
    }

    [Fact]
    public void Calculate_ShouldUseTheRoundedSafetyStockInTheReorderPoint()
    {
        var product = Product.Create(Sku.Create("ABC-123"), "Parafuso", unitCost: 20m, leadTimeDays: 1, packMultiple: 12);
        var demand = OneSale(historyDays: 64, quantity: 16); // d̄ = 0.25 and σd = 2

        var levels = ReplenishmentCalculator.Calculate(product, demand, Default);

        levels.SafetyStock.ShouldBe(4); // 1.65 × 2 × √1 = 3.3
        levels.ReorderPoint.ShouldBe(5); // 0.25 × 1 + 4 = 4.25 (with the raw 3.3 it would be 3.55 → 4)
        levels.EconomicOrderQuantity.ShouldBe(48); // √(2 × 91.25 × 50 / 5) = 42.72 → 43 → 4 packs of 12
    }

    [Fact]
    public void Calculate_WithManualDemand_ShouldHaveNoSafetyStock()
    {
        var product = Product.Create(
            Sku.Create("ABC-123"), "Parafuso", unitCost: 20m, leadTimeDays: 9, packMultiple: 12, manualDailyDemand: 10m);
        var demand = DailyDemand.Estimate([], firstSaleOn: null, Today, product.ManualDailyDemand);

        var levels = ReplenishmentCalculator.Calculate(product, demand, Default);

        levels.ShouldBe(new ReplenishmentLevels(SafetyStock: 0, ReorderPoint: 90, EconomicOrderQuantity: 276));
    }

    [Fact]
    public void Calculate_WithoutDemandData_ShouldBeZero()
    {
        var product = Product.Create(Sku.Create("ABC-123"), "Parafuso", unitCost: 20m, leadTimeDays: 9, packMultiple: 12);
        var demand = DailyDemand.Estimate([], firstSaleOn: null, Today, product.ManualDailyDemand);

        var levels = ReplenishmentCalculator.Calculate(product, demand, Default);

        levels.ShouldBe(new ReplenishmentLevels(0, 0, 0));
    }

    [Fact]
    public void Calculate_AboveIntRange_ShouldSaturate()
    {
        // The largest values a product accepts: one absurd product must not break the list of all of them.
        var product = Product.Create(
            Sku.Create("ABC-123"),
            "Parafuso",
            unitCost: 0.0001m,
            leadTimeDays: int.MaxValue,
            packMultiple: 12,
            manualDailyDemand: Product.MaxDecimalValue);
        var demand = DailyDemand.Estimate([], firstSaleOn: null, Today, product.ManualDailyDemand);

        var levels = ReplenishmentCalculator.Calculate(product, demand, Default);

        levels.ReorderPoint.ShouldBe(int.MaxValue);
        levels.EconomicOrderQuantity.ShouldBe(2_147_483_640); // the largest multiple of 12 that fits
    }

    [Fact]
    public void SafetyStock_AboveIntRange_ShouldSaturate()
    {
        ReplenishmentCalculator.SafetyStock(ServiceLevel.Default, 1_000_000_000m, int.MaxValue).ShouldBe(int.MaxValue);
    }

    [Fact]
    public void EconomicOrderQuantity_WithExtremeParameters_ShouldSaturate()
    {
        var parameters = ReplenishmentParameters.Create(decimal.MaxValue, 0.0000000000000000000000000001m);

        ReplenishmentCalculator
            .EconomicOrderQuantity(Product.MaxDecimalValue, 0.0001m, packMultiple: 1, parameters)
            .ShouldBe(int.MaxValue);
    }

    [Fact]
    public void Formulas_WithInvalidArguments_ShouldThrow()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.SafetyStock(ServiceLevel.Default, -1m, 1));
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.SafetyStock(ServiceLevel.Default, 1m, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.ReorderPoint(-1m, 1, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.ReorderPoint(1m, 0, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.ReorderPoint(1m, 1, -1));
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.EconomicOrderQuantity(-1m, 1m, 1, Default));
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.EconomicOrderQuantity(1m, 0m, 1, Default));
        Should.Throw<ArgumentOutOfRangeException>(() => ReplenishmentCalculator.EconomicOrderQuantity(1m, 1m, 0, Default));
    }
}
