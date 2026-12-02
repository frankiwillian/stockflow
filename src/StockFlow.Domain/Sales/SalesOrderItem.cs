namespace StockFlow.Domain.Sales;

/// <summary>One product of a sales order and the quantity sold. Part of the <see cref="SalesOrder"/> aggregate.</summary>
public sealed class SalesOrderItem
{
    internal SalesOrderItem(Guid productId, int quantity)
    {
        ProductId = productId;
        Quantity = quantity;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private SalesOrderItem()
    {
    }

    public Guid ProductId { get; }

    public int Quantity { get; }
}
