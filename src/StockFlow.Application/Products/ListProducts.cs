using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Products;

/// <summary>Products ordered by SKU, optionally filtered by part of the name or the exact SKU.</summary>
public sealed record ListProductsQuery(string? Search, int Page, int PageSize)
    : IQuery<PagedResult<ProductResponse>>, IPagedRequest, ICachedQuery
{
    public const int MaxSearchLength = 200;

    public string CacheGroup => CacheGroups.Catalog;

    /// <summary>What to look for, without the spaces around it. Null when there is nothing.</summary>
    internal string? Term => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();

    // The search comes last, because it can have any character.
    public string GetCacheKey(DateOnly today) => $"{Page}:{PageSize}:{Term}";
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
        var result = await products.ListAsync(request.Term, request.ToPageRequest(), cancellationToken);
        return result.Map(ProductResponse.From);
    }
}
