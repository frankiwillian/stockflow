using StockFlow.Application.Common.Messaging;

namespace StockFlow.Application.Stock;

/// <summary>On-hand, reserved and available quantities of a product.</summary>
public sealed record GetStockBalanceQuery(Guid ProductId) : IQuery<StockBalanceResponse>;

internal sealed class GetStockBalanceHandler(IStockRepository stock) : IQueryHandler<GetStockBalanceQuery, StockBalanceResponse>
{
    public async Task<StockBalanceResponse> HandleAsync(GetStockBalanceQuery request, CancellationToken cancellationToken) =>
        StockBalanceResponse.From(await stock.GetRequiredByProductIdAsync(request.ProductId, cancellationToken));
}
