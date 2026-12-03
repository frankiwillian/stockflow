using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Application.Purchasing;

public sealed record PurchaseSuggestionResponse
{
    /// <example>0193a8f6-1d2e-7c3b-8a4f-5e6d7c8b9a01</example>
    public Guid Id { get; init; }

    /// <example>0193a8f2-6c1e-7a4b-9d3e-2f6b8c0a1e57</example>
    public Guid ProductId { get; init; }

    /// <example>PAR-M8-50</example>
    public required string Sku { get; init; }

    /// <example>Parafuso sextavado M8 x 50 mm</example>
    public required string ProductName { get; init; }

    /// <summary>How much to buy: the economic order quantity when the suggestion was made.</summary>
    /// <example>276</example>
    public int Quantity { get; init; }

    /// <summary>Available balance that caused the suggestion. It does not follow the stock.</summary>
    /// <example>110</example>
    public int Available { get; init; }

    /// <summary>Reorder point when the suggestion was made.</summary>
    /// <example>110</example>
    public int ReorderPoint { get; init; }

    /// <summary>Open, Approved or Rejected.</summary>
    /// <example>Open</example>
    public PurchaseSuggestionStatus Status { get; init; }

    /// <example>2026-12-02T09:00:00-03:00</example>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When it was approved or rejected. Null while it is open.</summary>
    /// <example>2026-12-02T10:30:00-03:00</example>
    public DateTimeOffset? DecidedAt { get; init; }

    /// <summary>Who approved or rejected it. Null while it is open.</summary>
    /// <example>comprador</example>
    public string? DecidedBy { get; init; }

    internal static PurchaseSuggestionResponse From(SuggestedProduct item) => From(item.Suggestion, item.Product);

    internal static PurchaseSuggestionResponse From(PurchaseSuggestion suggestion, Product product) => new()
    {
        Id = suggestion.Id,
        ProductId = product.Id,
        Sku = product.Sku.Value,
        ProductName = product.Name,
        Quantity = suggestion.Quantity,
        Available = suggestion.Available,
        ReorderPoint = suggestion.ReorderPoint,
        Status = suggestion.Status,
        CreatedAt = suggestion.CreatedAt,
        DecidedAt = suggestion.DecidedAt,
        DecidedBy = suggestion.DecidedBy,
    };
}
