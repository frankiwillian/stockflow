using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Stock;

namespace StockFlow.Application.Sales;

/// <summary>Cancels an order that has not shipped and gives back its reservation. Cancelling twice changes nothing.</summary>
public sealed record CancelSalesOrderCommand(Guid Id) : ICommand<SalesOrderResponse>;

internal sealed class CancelSalesOrderHandler(
    ISalesOrderRepository orders,
    IStockRepository stock,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<CancelSalesOrderCommand, SalesOrderResponse>
{
    public async Task<SalesOrderResponse> HandleAsync(CancelSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await orders.GetRequiredAsync(request.Id, cancellationToken);
        var stockItems = await stock.ListForAsync(order, cancellationToken);

        order.Cancel(stockItems, currentUser.Name, clock.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SalesOrderResponse.From(order);
    }
}
