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

    /// <summary>Whether the balance is at or below the reorder point and there is something to buy. Without demand there is not.</summary>
    /// <param name="available">On-hand balance minus reservations.</param>
    public bool CallForPurchase(int available) => EconomicOrderQuantity > 0 && available <= ReorderPoint;

    /// <summary>
    /// Whether a change of the available balance calls for a purchase: it reached the reorder point, or goods arrived
    /// and were not enough to leave it. Falling further below is not a reason to buy again, because the purchase
    /// made at the crossing may be on its way. Without demand there is nothing to buy.
    /// </summary>
    /// <param name="availableBefore">Available balance before the change.</param>
    /// <param name="availableAfter">Available balance after the change.</param>
    public bool IsTimeToBuy(int availableBefore, int availableAfter) =>
        CallForPurchase(availableAfter)
        && (availableBefore > ReorderPoint || availableAfter > availableBefore);
}
