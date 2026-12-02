using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Stock;

namespace StockFlow.Application.Sales;

/// <summary>
/// Tries to reserve a new or waiting order now, without the Worker. It is AwaitingStock while any item is short;
/// a reserved order is left as it is.
/// </summary>
public sealed record ReserveSalesOrderCommand(Guid Id) : ICommand<SalesOrderResponse>;

internal sealed class ReserveSalesOrderHandler(
    ISalesOrderRepository orders,
    IStockRepository stock,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<ReserveSalesOrderCommand, SalesOrderResponse>
{
    public async Task<SalesOrderResponse> HandleAsync(ReserveSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await orders.GetRequiredAsync(request.Id, cancellationToken);
        var stockItems = await stock.ListForAsync(order, cancellationToken);

        order.Reserve(stockItems, currentUser.Name, clock.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SalesOrderResponse.From(order);
    }
}
