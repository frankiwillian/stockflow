using StockFlow.Domain.Common;
using StockFlow.Domain.Stock;

namespace StockFlow.Domain.Purchasing;

/// <summary>
/// What the system proposes to buy of one product because its available balance reached the reorder point
/// (docs/produto/visao.md). It keeps the numbers of that moment, so the buyer sees why it was made.
/// Repeating a decision changes nothing; changing it is not allowed.
/// </summary>
public sealed class PurchaseSuggestion
{
    public const int UserMaxLength = StockMovement.UserMaxLength;

    private PurchaseSuggestion(Guid id, Guid productId, int quantity, int available, int reorderPoint, DateTimeOffset createdAt)
    {
        Id = id;
        ProductId = productId;
        Quantity = quantity;
        Available = available;
        ReorderPoint = reorderPoint;
        Status = PurchaseSuggestionStatus.Open;
        CreatedAt = createdAt;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private PurchaseSuggestion()
    {
    }

    public Guid Id { get; }

    public Guid ProductId { get; }

    /// <summary>How much to buy: the economic order quantity when the suggestion was made.</summary>
    public int Quantity { get; }

    /// <summary>Available balance that caused the suggestion.</summary>
    public int Available { get; }

    /// <summary>Reorder point when the suggestion was made.</summary>
    public int ReorderPoint { get; }

    public PurchaseSuggestionStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary>When it was approved or rejected. Null while it is open.</summary>
    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Who approved or rejected it. Null while it is open.</summary>
    public string? DecidedBy { get; private set; }

    public static PurchaseSuggestion Create(Guid productId, int quantity, int available, int reorderPoint, DateTimeOffset createdAt)
    {
        if (productId == Guid.Empty)
        {
            throw new DomainException("purchase_suggestion.invalid_product", "Product is required.");
        }

        if (quantity <= 0)
        {
            throw new DomainException("purchase_suggestion.invalid_quantity", "Quantity must be greater than zero.");
        }

        return new PurchaseSuggestion(Guid.CreateVersion7(), productId, quantity, available, reorderPoint, createdAt);
    }

    public void Approve(string user, DateTimeOffset occurredAt) => Decide(PurchaseSuggestionStatus.Approved, user, occurredAt);

    public void Reject(string user, DateTimeOffset occurredAt) => Decide(PurchaseSuggestionStatus.Rejected, user, occurredAt);

    private void Decide(PurchaseSuggestionStatus decision, string user, DateTimeOffset occurredAt)
    {
        if (Status == decision)
        {
            return;
        }

        if (Status is not PurchaseSuggestionStatus.Open)
        {
            throw new DomainException(
                "purchase_suggestion.already_decided",
                $"The purchase suggestion is already {Status} and cannot become {decision}.");
        }

        var normalizedUser = user?.Trim();
        if (string.IsNullOrEmpty(normalizedUser) || normalizedUser.Length > UserMaxLength)
        {
            throw new DomainException(
                "purchase_suggestion.invalid_user",
                $"User is required and must have at most {UserMaxLength} characters.");
        }

        Status = decision;
        DecidedAt = occurredAt;
        DecidedBy = normalizedUser;
    }
}
