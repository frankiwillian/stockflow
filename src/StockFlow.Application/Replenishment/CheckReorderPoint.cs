using StockFlow.Application.Common.Events;
using StockFlow.Application.Stock;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

/// <summary>
/// Finds out which of the products that changed need a purchase. It runs in the Worker, so selling does not
/// wait for the demand of 90 days.
/// </summary>
public sealed class CheckReorderPoint(
    IReplenishmentReader reader,
    IEventOutbox outbox,
    ReplenishmentParameters parameters,
    TimeProvider clock) : IEventConsumer<StockLevelChanged>
{
    public async Task ConsumeAsync(StockLevelChanged integrationEvent, CancellationToken cancellationToken)
    {
        var changes = integrationEvent.Changes.ToDictionary(change => change.ProductId);
        var products = await reader.CalculateAsync(changes.Keys, parameters, clock, cancellationToken);

        foreach (var product in products)
        {
            // The event says whether this change called for a purchase, whenever it arrives. The balance of now says
            // whether it still does: goods may have arrived meanwhile. A later fall has its own event.
            var change = changes[product.Product.Id];
            if (product.Levels.IsTimeToBuy(change.AvailableBefore, change.AvailableAfter)
                && product.Available <= product.Levels.ReorderPoint)
            {
                outbox.Add(new StockBelowReorderPoint(
                    Guid.CreateVersion7(),
                    clock.GetUtcNow(),
                    product.Product.Id,
                    change.AvailableAfter,
                    product.Levels.ReorderPoint,
                    product.Levels.EconomicOrderQuantity));
            }
        }
    }
}
