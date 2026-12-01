using StockFlow.Domain.Common;

namespace StockFlow.Domain.Stock;

/// <summary>
/// Immutable audit record of one change to a stock balance: what changed, by how much,
/// the resulting balance, when, by whom, why and from which source document.
/// Created only by <see cref="StockItem"/>.
/// </summary>
public sealed class StockMovement
{
    public const int UserMaxLength = 100;
    public const int ReasonMaxLength = 500;
    public const int SourceDocumentMaxLength = 50;

    private StockMovement(
        StockItem item,
        StockMovementType type,
        int quantity,
        int balanceAfter,
        DateTimeOffset occurredAt,
        string user,
        string? reason,
        string? sourceDocument)
    {
        Id = Guid.CreateVersion7();
        StockItemId = item.Id;
        ProductId = item.ProductId;
        Type = type;
        Quantity = quantity;
        BalanceAfter = balanceAfter;
        OccurredAt = occurredAt;
        User = user;
        Reason = reason;
        SourceDocument = sourceDocument;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private StockMovement() => User = null!;

    public Guid Id { get; }

    public Guid StockItemId { get; }

    public Guid ProductId { get; }

    public StockMovementType Type { get; }

    /// <summary>Signed change to the on-hand balance: positive adds stock, negative removes it.</summary>
    public int Quantity { get; }

    /// <summary>On-hand balance right after this movement.</summary>
    public int BalanceAfter { get; }

    public DateTimeOffset OccurredAt { get; }

    public string User { get; }

    public string? Reason { get; }

    public string? SourceDocument { get; }

    /// <summary>Validates the audit data. Throws before the caller changes any balance.</summary>
    internal static StockMovement Create(
        StockItem item,
        StockMovementType type,
        int quantity,
        int balanceAfter,
        DateTimeOffset occurredAt,
        string? user,
        string? reason,
        string? sourceDocument)
    {
        if (occurredAt == default)
        {
            throw new DomainException("stock.invalid_occurred_at", "Movement date is required.");
        }

        var normalizedUser = user?.Trim();
        if (string.IsNullOrEmpty(normalizedUser) || normalizedUser.Length > UserMaxLength)
        {
            throw new DomainException(
                "stock.invalid_user",
                $"User is required and must have at most {UserMaxLength} characters.");
        }

        var normalizedReason = Optional(reason, ReasonMaxLength, "stock.invalid_reason", "Reason");
        var normalizedDocument = Optional(sourceDocument, SourceDocumentMaxLength, "stock.invalid_source_document", "Source document");

        return new StockMovement(item, type, quantity, balanceAfter, occurredAt, normalizedUser, normalizedReason, normalizedDocument);
    }

    private static string? Optional(string? value, int maxLength, string code, string field)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        if (normalized.Length > maxLength)
        {
            throw new DomainException(code, $"{field} must have at most {maxLength} characters.");
        }

        return normalized;
    }
}
