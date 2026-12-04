using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;

namespace StockFlow.Application.Sales;

/// <summary>
/// Ships a reserved order: its stock leaves the on-hand balance and the reservation, with one Sale movement
/// per item. Shipping a shipped order changes nothing, so a retried request never takes the stock twice.
/// </summary>
public sealed record ShipSalesOrderCommand(Guid Id) : ICommand<SalesOrderResponse>, IInvalidatesCache
{
    public IReadOnlyCollection<string> InvalidatedCacheGroups => [CacheGroups.AbcReport];
}

internal sealed class ShipSalesOrderHandler(
    ISalesOrderRepository orders,
    IStockRepository stock,
    IProductRepository products,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock) : ICommandHandler<ShipSalesOrderCommand, SalesOrderResponse>
{
    public async Task<SalesOrderResponse> HandleAsync(ShipSalesOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await orders.GetRequiredAsync(request.Id, cancellationToken);
        var stockItems = await stock.ListForAsync(order, cancellationToken);
        var orderProducts = await products.ListForAsync(order, cancellationToken);

        foreach (var movement in order.Ship(stockItems, currentUser.Name, clock.GetUtcNow()))
        {
            stock.AddMovement(movement);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SalesOrderResponse.From(order, orderProducts);
    }
}
