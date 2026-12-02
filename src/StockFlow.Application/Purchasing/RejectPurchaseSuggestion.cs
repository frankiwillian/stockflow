using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;

namespace StockFlow.Application.Purchasing;

/// <summary>Rejects an open suggestion. The next one comes when the balance reaches the reorder point again, or when goods arrive and are not enough. Rejecting twice changes nothing.</summary>
public sealed record RejectPurchaseSuggestionCommand(Guid Id) : ICommand<PurchaseSuggestionResponse>;

internal sealed class RejectPurchaseSuggestionHandler(
    IPurchaseSuggestionRepository suggestions,
    IProductRepository products,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<RejectPurchaseSuggestionCommand, PurchaseSuggestionResponse>
{
    public async Task<PurchaseSuggestionResponse> HandleAsync(RejectPurchaseSuggestionCommand request, CancellationToken cancellationToken)
    {
        var suggestion = await suggestions.GetRequiredAsync(request.Id, cancellationToken);
        var product = await products.GetRequiredAsync(suggestion.ProductId, cancellationToken);

        suggestion.Reject(currentUser.Name, clock.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PurchaseSuggestionResponse.From(suggestion, product);
    }
}
