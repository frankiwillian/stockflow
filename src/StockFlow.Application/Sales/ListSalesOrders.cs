using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Sales;

namespace StockFlow.Application.Sales;

/// <summary>Sales orders, newest first, optionally of one status only.</summary>
public sealed record ListSalesOrdersQuery(SalesOrderStatus? Status, int Page, int PageSize)
    : IQuery<PagedResult<SalesOrderSummaryResponse>>, IPagedRequest;

public sealed class ListSalesOrdersQueryValidator : AbstractValidator<ListSalesOrdersQuery>
{
    public ListSalesOrdersQueryValidator()
    {
        Include(new PagingValidator());
        RuleFor(q => q.Status).IsInEnum();
    }
}

internal sealed class ListSalesOrdersHandler(ISalesOrderRepository orders)
    : IQueryHandler<ListSalesOrdersQuery, PagedResult<SalesOrderSummaryResponse>>
{
    public Task<PagedResult<SalesOrderSummaryResponse>> HandleAsync(ListSalesOrdersQuery request, CancellationToken cancellationToken) =>
        orders.ListAsync(request.Status, request.ToPageRequest(), cancellationToken);
}
