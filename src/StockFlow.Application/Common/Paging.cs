using FluentValidation;

namespace StockFlow.Application.Common;

/// <summary>Page of a list, from the query string (<c>?page=1&amp;pageSize=20</c>).</summary>
/// <param name="Page">Page number, starting at 1.</param>
/// <param name="PageSize">Items per page, from 1 to 100.</param>
public sealed record PageRequest(int Page = 1, int PageSize = PageRequest.DefaultPageSize)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    /// <summary>Highest page whose offset still fits in an int with the largest page size.</summary>
    public const int MaxPage = int.MaxValue / MaxPageSize;

    public int Skip => (Page - 1) * PageSize;
}

/// <summary>One page of results and the total, so clients can build pagination.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new([.. Items.Select(map)], Page, PageSize, TotalCount);
}

/// <summary>A query that returns one page. Its validator includes <see cref="PagingValidator"/>.</summary>
public interface IPagedRequest
{
    int Page { get; }

    int PageSize { get; }
}

public static class PagedRequestExtensions
{
    public static PageRequest ToPageRequest(this IPagedRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new PageRequest(request.Page, request.PageSize);
    }
}

/// <summary>Paging limits shared by every paged query (<c>Include(new PagingValidator())</c>).</summary>
public sealed class PagingValidator : AbstractValidator<IPagedRequest>
{
    public PagingValidator()
    {
        RuleFor(r => r.Page).InclusiveBetween(1, PageRequest.MaxPage);
        RuleFor(r => r.PageSize).InclusiveBetween(1, PageRequest.MaxPageSize);
    }
}
