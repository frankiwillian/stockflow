using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Stock;

namespace StockFlow.Application.Sales;

/// <summary>
/// Tries again to reserve the orders that need the products that became available, oldest first. An order
/// that still does not fit is skipped, so it does not hold the stock that a newer one could use.
/// </summary>
public sealed class ReservePendingOrders(
    ISalesOrderRepository orders,
    IStockRepository stock,
    IEventOutbox outbox,
    ICurrentUser currentUser,
    TimeProvider clock) : IEventConsumer<StockBecameAvailable>
{
    public async Task ConsumeAsync(StockBecameAvailable integrationEvent, CancellationToken cancellationToken)
    {
        var pending = await orders.ListPendingReservationAsync(integrationEvent.ProductIds, cancellationToken);
        if (pending.Count == 0)
        {
            return;
        }

        var productIds = pending.SelectMany(order => order.Items).Select(item => item.ProductId).Distinct().ToList();
        var stockItems = await stock.ListByProductIdsAsync(productIds, cancellationToken);
        var now = clock.GetUtcNow();
        var levels = new StockLevels(stockItems);

        foreach (var order in pending)
        {
            order.Reserve(stockItems, currentUser.Name, now);
        }

        levels.PublishChanges(outbox, now);
    }
}
