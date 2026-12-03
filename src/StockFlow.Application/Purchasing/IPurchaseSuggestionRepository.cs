using StockFlow.Application.Common;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Application.Purchasing;

public interface IPurchaseSuggestionRepository
{
    /// <summary>The suggestion, tracked for changes.</summary>
    Task<PurchaseSuggestion?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the product has a suggestion waiting for the buyer. The database allows only one, so when two
    /// are added at once, the save of the second fails.
    /// </summary>
    Task<bool> HasOpenAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>What was already suggested of each product of the company. A product never suggested is left out.</summary>
    Task<IReadOnlyDictionary<Guid, PurchaseHistory>> ListHistoryAsync(CancellationToken cancellationToken);

    /// <summary>Suggestions and their products, newest first, optionally of one status only.</summary>
    Task<PagedResult<SuggestedProduct>> ListAsync(
        PurchaseSuggestionStatus? status,
        PageRequest page,
        CancellationToken cancellationToken);

    void Add(PurchaseSuggestion suggestion);
}

/// <summary>A suggestion and the product to buy, both read only.</summary>
public sealed record SuggestedProduct(PurchaseSuggestion Suggestion, Product Product);

internal static class PurchaseSuggestionRepositoryExtensions
{
    public static async Task<PurchaseSuggestion> GetRequiredAsync(
        this IPurchaseSuggestionRepository suggestions,
        Guid id,
        CancellationToken cancellationToken) =>
        await suggestions.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException("purchase_suggestion.not_found", $"Purchase suggestion '{id}' was not found.");
}
