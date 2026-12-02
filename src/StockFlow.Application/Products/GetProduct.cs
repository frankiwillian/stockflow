using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Products;

public sealed record GetProductQuery(Guid Id) : IQuery<ProductResponse>;

internal sealed class GetProductHandler(IProductRepository products) : IQueryHandler<GetProductQuery, ProductResponse>
{
    public async Task<ProductResponse> HandleAsync(GetProductQuery request, CancellationToken cancellationToken) =>
        ProductResponse.From(await products.GetRequiredAsync(request.Id, cancellationToken));
}
