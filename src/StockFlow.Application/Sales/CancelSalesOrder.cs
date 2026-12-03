using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;
using StockFlow.Domain.Sales;

namespace StockFlow.Application.Sales;

/// <summary>Cancels an order that has not shipped and gives back its reservation. Cancelling twice changes nothing.</summary>
public sealed record CancelSalesOrderCommand(Guid Id) : ICommand<SalesOrderResponse>;

internal sealed class CancelSalesOrderHandler(
    ISalesOrderRepository orders,
    IStockRepository stock,
    IProductRepository products,
    IUnitOfWork unitOfWork,
    IEventOutbox outbox,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<CancelSalesOrderCommand, SalesOrderResponse>
{
    public async Task<SalesOrderResponse> HandleAsync(CancelSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await orders.GetRequiredAsync(request.Id, cancellationToken);
        var stockItems = await stock.ListForAsync(order, cancellationToken);
        var orderProducts = await products.ListForAsync(order, cancellationToken);

        var now = clock.GetUtcNow();
        var hadReservation = order.Status is SalesOrderStatus.Reserved;

        order.Cancel(stockItems, currentUser.Name, now);

        if (hadReservation)
        {
            outbox.Add(new StockBecameAvailable(Guid.CreateVersion7(), now, [.. order.Items.Select(i => i.ProductId)]));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SalesOrderResponse.From(order, orderProducts);
    }
}
