namespace StockFlow.Domain.Stock;

public enum StockMovementType
{
    Inbound = 1,
    Outbound = 2,
    Adjustment = 3,

    /// <summary>Shipment of a sales order. The demand (S2-03) and the ABC curve (S2-04) use only these.</summary>
    Sale = 4,
}
