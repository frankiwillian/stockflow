using System.Globalization;
using StockFlow.Domain.Common;
using StockFlow.Domain.Stock;

namespace StockFlow.Domain.Sales;

/// <summary>
/// A customer order that commits stock while it waits and takes it out when shipped (docs/produto/visao.md).
/// Reservation is all or nothing: every item is reserved or none is, so stock is never held for an order
/// that cannot ship. Shipping a shipped order or cancelling a cancelled one changes nothing (idempotent).
/// The order receives the <see cref="StockItem"/>s of its products and changes them; the caller saves both together.
/// </summary>
public sealed class SalesOrder
{
    public const int CustomerNameMaxLength = 200;
    public const int UserMaxLength = StockMovement.UserMaxLength;
    public const int MaxItems = 100;

    private readonly List<SalesOrderItem> _items = [];

    private SalesOrder(Guid id, int number, string customerName, DateTimeOffset createdAt, string createdBy)
    {
        Id = id;
        Number = number;
        CustomerName = customerName;
        Status = SalesOrderStatus.Created;
        CreatedAt = createdAt;
        CreatedBy = createdBy;
        StatusChangedAt = createdAt;
        StatusChangedBy = createdBy;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private SalesOrder()
    {
        CustomerName = null!;
        CreatedBy = null!;
        StatusChangedBy = null!;
    }

    public Guid Id { get; }

    /// <summary>Sequential and unique. People see it as <see cref="DocumentNumber"/>.</summary>
    public int Number { get; }

    /// <summary>The order as a source document, such as SO-000123. Every sale movement of the order carries it.</summary>
    public string DocumentNumber => FormatDocumentNumber(Number);

    public string CustomerName { get; }

    public SalesOrderStatus Status { get; private set; }

    /// <summary>No stock is reserved yet, and <see cref="Reserve"/> can still do it.</summary>
    public bool IsPendingReservation => Status is SalesOrderStatus.Created or SalesOrderStatus.AwaitingStock;

    public IReadOnlyList<SalesOrderItem> Items => _items;

    public DateTimeOffset CreatedAt { get; }

    public string CreatedBy { get; }

    /// <summary>When the status last changed (the creation, until the first change).</summary>
    public DateTimeOffset StatusChangedAt { get; private set; }

    /// <summary>Who changed the status last (whoever created the order, until the first change).</summary>
    public string StatusChangedBy { get; private set; }

    public static string FormatDocumentNumber(int number) =>
        string.Create(CultureInfo.InvariantCulture, $"SO-{number:D6}");

    /// <param name="number">Next value of the order number sequence.</param>
    /// <param name="customerName">Who is buying, up to <see cref="CustomerNameMaxLength"/> characters.</param>
    /// <param name="items">One line per product, from 1 to <see cref="MaxItems"/> lines.</param>
    /// <param name="user">Who created the order.</param>
    /// <param name="createdAt">When the order was created.</param>
    public static SalesOrder Create(
        int number,
        string customerName,
        IEnumerable<(Guid ProductId, int Quantity)> items,
        string user,
        DateTimeOffset createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);
        ArgumentNullException.ThrowIfNull(items);

        var normalizedCustomer = customerName?.Trim();
        if (string.IsNullOrEmpty(normalizedCustomer) || normalizedCustomer.Length > CustomerNameMaxLength)
        {
            throw new DomainException(
                "sales_order.invalid_customer",
                $"Customer name is required and must have at most {CustomerNameMaxLength} characters.");
        }

        var normalizedUser = ValidateAudit(user, createdAt);
        var order = new SalesOrder(Guid.CreateVersion7(), number, normalizedCustomer, createdAt, normalizedUser);

        foreach (var (productId, quantity) in items)
        {
            order.AddItem(productId, quantity);
        }

        if (order._items.Count == 0)
        {
            throw new DomainException("sales_order.no_items", "A sales order needs at least one item.");
        }

        return order;
    }

    /// <summary>
    /// Reserves every item if all of them have available stock; otherwise reserves nothing and waits for stock.
    /// Tried again while waiting, it reserves once the stock is there. A reserved order is left as it is.
    /// </summary>
    /// <param name="stock">The stock items of the order's products (others are ignored).</param>
    /// <param name="user">Who asked for the reservation.</param>
    /// <param name="occurredAt">When it happened.</param>
    public void Reserve(IReadOnlyCollection<StockItem> stock, string user, DateTimeOffset occurredAt)
    {
        if (Status is SalesOrderStatus.Reserved)
        {
            return;
        }

        EnsureStatus("reserve", [SalesOrderStatus.Created, SalesOrderStatus.AwaitingStock]);
        var normalizedUser = ValidateAudit(user, occurredAt);
        var lines = MatchStock(stock);

        if (lines.TrueForAll(line => line.Stock.Available >= line.Item.Quantity))
        {
            foreach (var (item, stockItem) in lines)
            {
                stockItem.Reserve(item.Quantity);
            }

            ChangeStatus(SalesOrderStatus.Reserved, normalizedUser, occurredAt);
        }
        else if (Status is SalesOrderStatus.Created)
        {
            ChangeStatus(SalesOrderStatus.AwaitingStock, normalizedUser, occurredAt);
        }
    }

    /// <summary>
    /// Takes the reserved stock out: one <see cref="StockMovementType.Sale"/> movement per item, referencing
    /// <see cref="DocumentNumber"/>. Only reserved orders ship; a shipped order returns no movements.
    /// </summary>
    /// <returns>The movements to persist with the order. Empty when the order was already shipped.</returns>
    public IReadOnlyList<StockMovement> Ship(IReadOnlyCollection<StockItem> stock, string user, DateTimeOffset occurredAt)
    {
        if (Status is SalesOrderStatus.Shipped)
        {
            return [];
        }

        EnsureStatus("ship", [SalesOrderStatus.Reserved]);
        var normalizedUser = ValidateAudit(user, occurredAt);
        var lines = MatchStock(stock);
        EnsureReserved(lines);

        // Every check is done, so no line can fail after another one changed its stock.
        var movements = new List<StockMovement>(lines.Count);
        foreach (var (item, stockItem) in lines)
        {
            movements.Add(stockItem.ShipReserved(item.Quantity, normalizedUser, occurredAt, DocumentNumber));
        }

        ChangeStatus(SalesOrderStatus.Shipped, normalizedUser, occurredAt);
        return movements;
    }

    /// <summary>Cancels an order that has not shipped, giving back its reservation if it had one.</summary>
    public void Cancel(IReadOnlyCollection<StockItem> stock, string user, DateTimeOffset occurredAt)
    {
        if (Status is SalesOrderStatus.Cancelled)
        {
            return;
        }

        EnsureStatus("cancel", [SalesOrderStatus.Created, SalesOrderStatus.AwaitingStock, SalesOrderStatus.Reserved]);
        var normalizedUser = ValidateAudit(user, occurredAt);

        if (Status is SalesOrderStatus.Reserved)
        {
            var lines = MatchStock(stock);
            EnsureReserved(lines);

            foreach (var (item, stockItem) in lines)
            {
                stockItem.Release(item.Quantity);
            }
        }

        ChangeStatus(SalesOrderStatus.Cancelled, normalizedUser, occurredAt);
    }

    private static string ValidateAudit(string? user, DateTimeOffset occurredAt)
    {
        var normalizedUser = user?.Trim();
        if (string.IsNullOrEmpty(normalizedUser) || normalizedUser.Length > UserMaxLength)
        {
            throw new DomainException(
                "sales_order.invalid_user",
                $"User is required and must have at most {UserMaxLength} characters.");
        }

        if (occurredAt == default)
        {
            throw new DomainException("sales_order.invalid_date", "Date is required.");
        }

        return normalizedUser;
    }

    /// <summary>Stock reserved by this order is always there unless the data is corrupted; checked so changes stay atomic.</summary>
    private static void EnsureReserved(List<(SalesOrderItem Item, StockItem Stock)> lines)
    {
        foreach (var (item, stockItem) in lines)
        {
            if (stockItem.Reserved < item.Quantity)
            {
                throw new DomainException(
                    "stock.insufficient_reserved",
                    $"Not enough reserved stock for product '{item.ProductId}': reserved is {stockItem.Reserved}, the order needs {item.Quantity}.");
            }
        }
    }

    private void AddItem(Guid productId, int quantity)
    {
        if (productId == Guid.Empty)
        {
            throw new DomainException("sales_order.invalid_product", "Every item needs a product.");
        }

        if (quantity <= 0)
        {
            throw new DomainException("sales_order.invalid_quantity", "Item quantity must be greater than zero.");
        }

        if (_items.Exists(item => item.ProductId == productId))
        {
            throw new DomainException(
                "sales_order.duplicate_product",
                $"Product '{productId}' appears more than once. Use one item per product.");
        }

        if (_items.Count == MaxItems)
        {
            throw new DomainException("sales_order.too_many_items", $"A sales order can have at most {MaxItems} items.");
        }

        _items.Add(new SalesOrderItem(productId, quantity));
    }

    private void EnsureStatus(string action, ReadOnlySpan<SalesOrderStatus> allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new DomainException(
                "sales_order.invalid_status",
                $"Cannot {action} sales order {DocumentNumber}: it is {Status}.");
        }
    }

    private List<(SalesOrderItem Item, StockItem Stock)> MatchStock(IReadOnlyCollection<StockItem> stock)
    {
        ArgumentNullException.ThrowIfNull(stock);

        var lines = new List<(SalesOrderItem Item, StockItem Stock)>(_items.Count);
        foreach (var item in _items)
        {
            var stockItem = stock.FirstOrDefault(s => s.ProductId == item.ProductId)
                ?? throw new ArgumentException($"The stock of product '{item.ProductId}' was not given.", nameof(stock));
            lines.Add((item, stockItem));
        }

        return lines;
    }

    private void ChangeStatus(SalesOrderStatus status, string user, DateTimeOffset occurredAt)
    {
        Status = status;
        StatusChangedAt = occurredAt;
        StatusChangedBy = user;
    }
}
