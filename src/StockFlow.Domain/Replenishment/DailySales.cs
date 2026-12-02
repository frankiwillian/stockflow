namespace StockFlow.Domain.Replenishment;

/// <summary>Units of one product sold on one day.</summary>
public sealed record DailySales
{
    /// <param name="date">Day of the shipment.</param>
    /// <param name="quantity">
    /// Units sold, never negative. Sale movements store the quantity with a negative sign, so it must be inverted first.
    /// </param>
    public DailySales(DateOnly date, long quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        Date = date;
        Quantity = quantity;
    }

    public DateOnly Date { get; }

    public long Quantity { get; }
}
