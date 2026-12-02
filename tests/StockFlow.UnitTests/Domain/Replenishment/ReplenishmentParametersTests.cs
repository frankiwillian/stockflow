using StockFlow.Domain.Common;
using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Domain.Replenishment;

public class ReplenishmentParametersTests
{
    [Fact]
    public void Default_ShouldBe50PerOrderAnd25PercentAYear()
    {
        ReplenishmentParameters.Default.OrderCost.ShouldBe(50m);
        ReplenishmentParameters.Default.AnnualHoldingRate.ShouldBe(0.25m);
    }

    [Theory]
    [InlineData(0.01, 0.01)]
    [InlineData(120, 0.3)]
    [InlineData(1, 1)]
    public void Create_WithValidValues_ShouldKeepThem(double orderCost, double annualHoldingRate)
    {
        var parameters = ReplenishmentParameters.Create((decimal)orderCost, (decimal)annualHoldingRate);

        parameters.OrderCost.ShouldBe((decimal)orderCost);
        parameters.AnnualHoldingRate.ShouldBe((decimal)annualHoldingRate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void Create_WithNonPositiveOrderCost_ShouldThrow(double orderCost)
    {
        var exception = Should.Throw<DomainException>(() => ReplenishmentParameters.Create(orderCost: (decimal)orderCost));

        exception.Code.ShouldBe("replenishment.invalid_order_cost");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.25)]
    [InlineData(1.01)]
    [InlineData(25)] // 25% typed as 25 instead of 0.25
    public void Create_WithHoldingRateOutOfRange_ShouldThrow(double annualHoldingRate)
    {
        var exception = Should.Throw<DomainException>(() =>
            ReplenishmentParameters.Create(annualHoldingRate: (decimal)annualHoldingRate));

        exception.Code.ShouldBe("replenishment.invalid_holding_rate");
    }
}
