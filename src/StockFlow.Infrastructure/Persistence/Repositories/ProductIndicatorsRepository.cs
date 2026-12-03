using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class ProductIndicatorsRepository(StockFlowDbContext context) : IProductIndicatorsRepository
{
    public async Task<IReadOnlyDictionary<Guid, ProductIndicators>> ListAsync(
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken) =>
        await (productIds is null
                ? context.ProductIndicators
                : context.ProductIndicators.Where(indicators => productIds.Contains(indicators.ProductId)))
            .ToDictionaryAsync(indicators => indicators.ProductId, cancellationToken);

    public void Add(ProductIndicators indicators) => context.ProductIndicators.Add(indicators);
}
