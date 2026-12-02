using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Sales;

public sealed record GetSalesOrderQuery(Guid Id) : IQuery<SalesOrderResponse>;

internal sealed class GetSalesOrderHandler(ISalesOrderRepository orders) : IQueryHandler<GetSalesOrderQuery, SalesOrderResponse>
{
    public async Task<SalesOrderResponse> HandleAsync(GetSalesOrderQuery request, CancellationToken cancellationToken) =>
        SalesOrderResponse.From(await orders.GetRequiredAsync(request.Id, cancellationToken));
}
