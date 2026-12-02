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
}
