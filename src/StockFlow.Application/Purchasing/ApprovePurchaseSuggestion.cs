using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;

namespace StockFlow.Application.Purchasing;

/// <summary>Approves an open suggestion. The goods enter stock later, as an inbound movement. Approving twice changes nothing.</summary>
public sealed record ApprovePurchaseSuggestionCommand(Guid Id) : ICommand<PurchaseSuggestionResponse>;

internal sealed class ApprovePurchaseSuggestionHandler(
    IPurchaseSuggestionRepository suggestions,
    IProductRepository products,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<ApprovePurchaseSuggestionCommand, PurchaseSuggestionResponse>
{
    public async Task<PurchaseSuggestionResponse> HandleAsync(ApprovePurchaseSuggestionCommand request, CancellationToken cancellationToken)
    {
        var suggestion = await suggestions.GetRequiredAsync(request.Id, cancellationToken);
        var product = await products.GetRequiredAsync(suggestion.ProductId, cancellationToken);

        suggestion.Approve(currentUser.Name, clock.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PurchaseSuggestionResponse.From(suggestion, product);
    }
}
