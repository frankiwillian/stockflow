namespace StockFlow.Domain.Sales;

/// <summary>
/// Lifecycle of a sales order. Created → Reserved or AwaitingStock → Shipped; any status before Shipped can be Cancelled.
/// </summary>
public enum SalesOrderStatus
{
    /// <summary>Accepted, reservation not tried yet.</summary>
    Created = 1,

    /// <summary>Some item had no available stock, so nothing is reserved.</summary>
    AwaitingStock = 2,

    /// <summary>Every item has its quantity reserved.</summary>
    Reserved = 3,

    /// <summary>Stock left the warehouse. Final.</summary>
    Shipped = 4,

    /// <summary>Final. Any reservation was given back.</summary>
    Cancelled = 5,
}
