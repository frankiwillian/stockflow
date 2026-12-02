using StockFlow.Domain.Common;

namespace StockFlow.Domain.Stock;

/// <summary>
/// Stock balance of one product. The on-hand balance never goes negative, reservations never exceed it
/// (0 ≤ Reserved ≤ OnHand), and every change to the on-hand balance returns the <see cref="StockMovement"/>
/// that audits it; the caller persists both together. Reservations change only through a sales order,
/// which audits them. The movement history is not kept here: it is read with a paged query.
/// </summary>
public sealed class StockItem
{
    private StockItem(Guid id, Guid productId)
    {
        Id = id;
        ProductId = productId;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private StockItem()
    {
    }

    public Guid Id { get; }

    public Guid ProductId { get; }

    /// <summary>Physical quantity in stock.</summary>
    public int OnHand { get; private set; }

    /// <summary>Quantity committed to sales orders not shipped yet.</summary>
    public int Reserved { get; private set; }

    public int Available => OnHand - Reserved;

    public static StockItem Create(Guid productId)
    {
        if (productId == Guid.Empty)
        {
            throw new DomainException("stock.invalid_product", "Product is required.");
        }

        return new StockItem(Guid.CreateVersion7(), productId);
    }

    public StockMovement Receive(int quantity, string user, DateTimeOffset occurredAt, string? reason = null, string? sourceDocument = null)
    {
        EnsurePositive(quantity);
        return Apply(StockMovementType.Inbound, quantity, user, occurredAt, reason, sourceDocument);
    }

    /// <summary>Manual outbound. Reserved stock belongs to sales orders, so only the available balance can leave.</summary>
    public StockMovement Issue(int quantity, string user, DateTimeOffset occurredAt, string? reason = null, string? sourceDocument = null)
    {
        EnsurePositive(quantity);
        EnsureAvailable(quantity);
        return Apply(StockMovementType.Outbound, -quantity, user, occurredAt, reason, sourceDocument);
    }

    /// <summary>
    /// Inventory adjustment by difference: a positive delta adds stock, a negative one removes it.
    /// A negative delta cannot take reserved stock: cancel the order first.
    /// </summary>
    public StockMovement Adjust(int delta, string user, DateTimeOffset occurredAt, string reason, string? sourceDocument = null)
    {
        if (delta == 0)
        {
            throw new DomainException("stock.invalid_quantity", "Adjustment cannot be zero.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("stock.reason_required", "Adjustments require a reason.");
        }

        if (delta < 0)
        {
            // long: -int.MinValue does not fit in an int.
            EnsureAvailable(-(long)delta);
        }

        return Apply(StockMovementType.Adjustment, delta, user, occurredAt, reason, sourceDocument);
    }

    /// <summary>Commits available stock to a sales order. The on-hand balance does not change.</summary>
    internal void Reserve(int quantity)
    {
        EnsurePositive(quantity);
        EnsureAvailable(quantity);
        Reserved += quantity;
    }

    /// <summary>Gives back stock reserved for a sales order that will not ship.</summary>
    internal void Release(int quantity)
    {
        EnsurePositive(quantity);
        EnsureReserved(quantity);
        Reserved -= quantity;
    }

    /// <summary>
    /// Ships stock reserved for a sales order: it leaves the on-hand balance and the reservation together,
    /// audited by a <see cref="StockMovementType.Sale"/> movement that references the order.
    /// </summary>
    internal StockMovement ShipReserved(int quantity, string user, DateTimeOffset occurredAt, string sourceDocument)
    {
        EnsurePositive(quantity);
        EnsureReserved(quantity);

        if (string.IsNullOrWhiteSpace(sourceDocument))
        {
            throw new DomainException("stock.source_document_required", "Sales must reference the sales order number.");
        }

        // Apply validates the audit data before changing OnHand; Reserved changes only after it succeeds.
        var movement = Apply(StockMovementType.Sale, -quantity, user, occurredAt, reason: null, sourceDocument);
        Reserved -= quantity;
        return movement;
    }

    private static void EnsurePositive(int quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainException("stock.invalid_quantity", "Quantity must be greater than zero.");
        }
    }

    private void EnsureAvailable(long quantity)
    {
        if (quantity > Available)
        {
            throw new DomainException(
                "stock.insufficient_stock",
                $"Not enough available stock: on hand is {OnHand}, reserved is {Reserved}, available is {Available}, requested {quantity}.");
        }
    }

    private void EnsureReserved(int quantity)
    {
        if (quantity > Reserved)
        {
            throw new DomainException(
                "stock.insufficient_reserved",
                $"Not enough reserved stock: reserved is {Reserved}, requested {quantity}.");
        }
    }

    private StockMovement Apply(
        StockMovementType type,
        int signedQuantity,
        string user,
        DateTimeOffset occurredAt,
        string? reason,
        string? sourceDocument)
    {
        var newBalance = (long)OnHand + signedQuantity;

        if (newBalance < 0)
        {
            throw new DomainException(
                "stock.insufficient_stock",
                $"Not enough stock: on hand is {OnHand}, requested change is {signedQuantity}.");
        }

        if (newBalance > int.MaxValue)
        {
            throw new DomainException("stock.balance_overflow", "Resulting balance is too large.");
        }

        // Builds (and validates) the audit record before touching the balance.
        var movement = StockMovement.Create(this, type, signedQuantity, (int)newBalance, occurredAt, user, reason, sourceDocument);
        OnHand = (int)newBalance;
        return movement;
    }
}
