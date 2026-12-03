using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;

namespace StockFlow.Application.Sales;

public sealed record GetSalesOrderQuery(Guid Id) : IQuery<SalesOrderResponse>;

internal sealed class GetSalesOrderHandler(ISalesOrderRepository orders, IProductRepository products)
    : IQueryHandler<GetSalesOrderQuery, SalesOrderResponse>
{
    public async Task<SalesOrderResponse> HandleAsync(GetSalesOrderQuery request, CancellationToken cancellationToken)
    {
        var order = await orders.GetRequiredAsync(request.Id, cancellationToken);
        return SalesOrderResponse.From(order, await products.ListForAsync(order, cancellationToken));
    }
}
