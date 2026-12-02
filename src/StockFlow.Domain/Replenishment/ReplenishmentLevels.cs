namespace StockFlow.Domain.Replenishment;

/// <summary>When and how much to buy of one product, in whole units.</summary>
/// <param name="SafetyStock">Extra stock that covers demand above the average during the lead time.</param>
/// <param name="ReorderPoint">Buy when the available balance is at or below this quantity.</param>
/// <param name="EconomicOrderQuantity">How much to buy, a multiple of the product's pack. Zero when there is no demand.</param>
public sealed record ReplenishmentLevels(int SafetyStock, int ReorderPoint, int EconomicOrderQuantity)
{
    /// <param name="available">On-hand balance minus reservations.</param>
    public ReplenishmentStatus StatusFor(int available) => available switch
    {
        <= 0 => ReplenishmentStatus.Stockout,
        _ when available <= ReorderPoint => ReplenishmentStatus.Attention,
        _ => ReplenishmentStatus.Ok,
    };
}
