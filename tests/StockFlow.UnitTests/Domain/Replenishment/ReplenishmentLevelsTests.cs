using StockFlow.Domain.Replenishment;

namespace StockFlow.UnitTests.Domain.Replenishment;

public class ReplenishmentLevelsTests
{
    [Theory]
    [InlineData(110, 111, ReplenishmentStatus.Ok)]
    [InlineData(110, 110, ReplenishmentStatus.Attention)] // at the reorder point it is already time to buy
    [InlineData(110, 1, ReplenishmentStatus.Attention)]
    [InlineData(110, 0, ReplenishmentStatus.Stockout)]
    [InlineData(110, -1, ReplenishmentStatus.Stockout)]
    [InlineData(0, 1, ReplenishmentStatus.Ok)]
    [InlineData(0, 0, ReplenishmentStatus.Stockout)] // without demand too: it may not sell because it is out of stock
    public void StatusFor_ShouldCompareAvailableWithReorderPoint(int reorderPoint, int available, ReplenishmentStatus expected)
    {
        var levels = new ReplenishmentLevels(SafetyStock: 0, reorderPoint, EconomicOrderQuantity: 0);

        levels.StatusFor(available).ShouldBe(expected);
    }

    [Theory]
    [InlineData(111, 110, true)] // reached the reorder point
    [InlineData(200, 0, true)] // went past it at once
    [InlineData(112, 111, false)] // still above
    [InlineData(110, 109, false)] // was already there: the suggestion came when it crossed
    [InlineData(0, 50, true)] // goods arrived and were not enough
    [InlineData(0, 110, true)]
    [InlineData(0, 111, false)] // goods arrived and were enough
    [InlineData(50, 50, false)]
    public void IsTimeToBuy_ShouldBeTrueWhenCrossingOrWhenAnArrivalIsNotEnough(int before, int after, bool expected) =>
        new ReplenishmentLevels(SafetyStock: 20, ReorderPoint: 110, EconomicOrderQuantity: 276)
            .IsTimeToBuy(before, after).ShouldBe(expected);

    [Fact]
    public void IsTimeToBuy_WithoutDemand_ShouldBeFalse() =>
        new ReplenishmentLevels(SafetyStock: 0, ReorderPoint: 0, EconomicOrderQuantity: 0).IsTimeToBuy(5, 0).ShouldBeFalse();

    [Theory]
    [InlineData(111, 276, false)]
    [InlineData(110, 276, true)]
    [InlineData(-1, 276, true)]
    [InlineData(0, 0, false)] // nothing to buy without demand
    public void CallForPurchase_ShouldBeTrueAtOrBelowTheReorderPoint(int available, int quantity, bool expected) =>
        new ReplenishmentLevels(SafetyStock: 20, ReorderPoint: 110, quantity).CallForPurchase(available).ShouldBe(expected);
}
