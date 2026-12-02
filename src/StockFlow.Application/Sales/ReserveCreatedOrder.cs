using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Stock;

namespace StockFlow.Application.Sales;

/// <summary>Reserves the stock of a new order, or leaves it waiting for stock.</summary>
public sealed class ReserveCreatedOrder(
    ISalesOrderRepository orders,
    IStockRepository stock,
    IEventOutbox outbox,
    ICurrentUser currentUser,
    TimeProvider clock) : IEventConsumer<SalesOrderCreated>
{
    public async Task ConsumeAsync(SalesOrderCreated integrationEvent, CancellationToken cancellationToken)
    {
        var order = await orders.GetRequiredAsync(integrationEvent.OrderId, cancellationToken);

        // Cancelled or reserved by hand in the meantime: nothing left to do.
        if (!order.IsPendingReservation)
        {
            return;
        }

        var stockItems = await stock.ListForAsync(order, cancellationToken);
        var now = clock.GetUtcNow();
        var levels = new StockLevels(stockItems);

        order.Reserve(stockItems, currentUser.Name, now);
        levels.PublishChanges(outbox, now);
    }
}
