using StockFlow.Application.Common.Events;
using StockFlow.Application.Products;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Application.Purchasing;

/// <summary>Suggests buying a product, unless the buyer still has a suggestion of it to decide.</summary>
public sealed class CreatePurchaseSuggestion(
    IPurchaseSuggestionRepository suggestions,
    IProductRepository products,
    TimeProvider clock) : IEventConsumer<StockBelowReorderPoint>
{
    public async Task ConsumeAsync(StockBelowReorderPoint integrationEvent, CancellationToken cancellationToken)
    {
        // Read before anything is saved from its id, because only the products of the company of the event are found.
        var product = await products.GetRequiredAsync(integrationEvent.ProductId, cancellationToken);

        if (await suggestions.HasOpenAsync(product.Id, cancellationToken))
        {
            return;
        }

        suggestions.Add(PurchaseSuggestion.Create(
            product.Id,
            integrationEvent.EconomicOrderQuantity,
            integrationEvent.Available,
            integrationEvent.ReorderPoint,
            clock.GetUtcNow()));
    }
}
