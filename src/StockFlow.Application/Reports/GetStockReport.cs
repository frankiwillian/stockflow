using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Reports;

/// <summary>What the stock is worth now and how many products need attention. Not cached: it changes with every movement.</summary>
public sealed record GetStockReportQuery : IQuery<StockReportResponse>;

internal sealed class GetStockReportHandler(IReplenishmentReader reader, ReplenishmentParameters parameters, TimeProvider clock)
    : IQueryHandler<GetStockReportQuery, StockReportResponse>
{
    public async Task<StockReportResponse> HandleAsync(GetStockReportQuery request, CancellationToken cancellationToken)
    {
        var products = await reader.CalculateAsync(productIds: null, parameters, clock, cancellationToken);

        return new StockReportResponse
        {
            StockValue = products.Sum(item => item.OnHand * item.Product.UnitCost),
            ProductCount = products.Count,
            StockoutCount = products.Count(item => item.Status == ReplenishmentStatus.Stockout),
            AttentionCount = products.Count(item => item.Status == ReplenishmentStatus.Attention),
        };
    }
}
