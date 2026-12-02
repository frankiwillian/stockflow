using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Stock;

/// <summary>Stock movements of a product, newest first.</summary>
public sealed record GetStockHistoryQuery(Guid ProductId, int Page, int PageSize)
    : IQuery<PagedResult<StockMovementResponse>>, IPagedRequest;

public sealed class GetStockHistoryQueryValidator : AbstractValidator<GetStockHistoryQuery>
{
    public GetStockHistoryQueryValidator() => Include(new PagingValidator());
}

internal sealed class GetStockHistoryHandler(IStockRepository stock)
    : IQueryHandler<GetStockHistoryQuery, PagedResult<StockMovementResponse>>
{
    public async Task<PagedResult<StockMovementResponse>> HandleAsync(GetStockHistoryQuery request, CancellationToken cancellationToken)
    {
        // Distinguishes "unknown product" (404) from "no movements yet" (empty page).
        var item = await stock.GetRequiredByProductIdAsync(request.ProductId, cancellationToken);

        var result = await stock.ListMovementsAsync(item.Id, request.ToPageRequest(), cancellationToken);
        return result.Map(StockMovementResponse.From);
    }
}
