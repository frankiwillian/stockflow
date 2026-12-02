using StockFlow.Application.Common.Events;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Application.Purchasing;

/// <summary>Suggests buying a product, unless the buyer still has a suggestion of it to decide.</summary>
public sealed class CreatePurchaseSuggestion(IPurchaseSuggestionRepository suggestions, TimeProvider clock)
    : IEventConsumer<StockBelowReorderPoint>
{
    public async Task ConsumeAsync(StockBelowReorderPoint integrationEvent, CancellationToken cancellationToken)
    {
        if (await suggestions.HasOpenAsync(integrationEvent.ProductId, cancellationToken))
        {
            return;
        }

        suggestions.Add(PurchaseSuggestion.Create(
            integrationEvent.ProductId,
            integrationEvent.EconomicOrderQuantity,
            integrationEvent.Available,
            integrationEvent.ReorderPoint,
            clock.GetUtcNow()));
    }
}
