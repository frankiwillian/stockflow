using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Products;

/// <summary>Products ordered by SKU, optionally filtered by a text contained in the SKU or the name.</summary>
public sealed record ListProductsQuery(string? Search, int Page, int PageSize)
    : IQuery<PagedResult<ProductResponse>>, IPagedRequest
{
    public const int MaxSearchLength = 200;
}

public sealed class ListProductsQueryValidator : AbstractValidator<ListProductsQuery>
{
    public ListProductsQueryValidator()
    {
        Include(new PagingValidator());
        RuleFor(q => q.Search).MaximumLength(ListProductsQuery.MaxSearchLength);
    }
}

internal sealed class ListProductsHandler(IProductRepository products)
    : IQueryHandler<ListProductsQuery, PagedResult<ProductResponse>>
{
    public async Task<PagedResult<ProductResponse>> HandleAsync(ListProductsQuery request, CancellationToken cancellationToken)
    {
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var result = await products.ListAsync(search, request.ToPageRequest(), cancellationToken);
        return result.Map(ProductResponse.From);
    }
}
