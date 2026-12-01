using StockFlow.Domain.Common;

namespace StockFlow.Domain.Stock;

/// <summary>
/// Stock balance of one product. The on-hand balance never goes negative, and every change
/// returns the <see cref="StockMovement"/> that audits it; the caller persists both together.
/// The movement history is not kept here: it is read with a paged query.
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

    /// <summary>Quantity committed to orders not shipped yet. Always 0 until reservations exist (S2-02).</summary>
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

    public StockMovement Issue(int quantity, string user, DateTimeOffset occurredAt, string? reason = null, string? sourceDocument = null)
    {
        // Checks the on-hand balance. Once reservations exist (S2-02), decide whether to check Available instead.
        EnsurePositive(quantity);
        return Apply(StockMovementType.Outbound, -quantity, user, occurredAt, reason, sourceDocument);
    }

    /// <summary>Inventory adjustment by difference: a positive delta adds stock, a negative one removes it.</summary>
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

        return Apply(StockMovementType.Adjustment, delta, user, occurredAt, reason, sourceDocument);
    }

    private static void EnsurePositive(int quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainException("stock.invalid_quantity", "Quantity must be greater than zero.");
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
