using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class ProductIndicatorsRepository(StockFlowDbContext context) : IProductIndicatorsRepository
{
    public async Task<IReadOnlyDictionary<Guid, ProductIndicators>> ListAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        await context.ProductIndicators.AsNoTracking()
            .Where(indicators => productIds.Contains(indicators.ProductId))
            .ToDictionaryAsync(indicators => indicators.ProductId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, ProductIndicators>> ListForUpdateAsync(CancellationToken cancellationToken) =>
        await context.ProductIndicators.ToDictionaryAsync(indicators => indicators.ProductId, cancellationToken);

    public void Add(ProductIndicators indicators) => context.ProductIndicators.Add(indicators);
}
