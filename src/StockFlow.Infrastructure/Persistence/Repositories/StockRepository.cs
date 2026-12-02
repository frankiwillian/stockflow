using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class StockRepository(StockFlowDbContext context) : IStockRepository
{
    public Task<StockItem?> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken) =>
        context.StockItems.SingleOrDefaultAsync(i => i.ProductId == productId, cancellationToken);

    public async Task<IReadOnlyList<StockItem>> ListByProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        await context.StockItems.Where(i => productIds.Contains(i.ProductId)).ToListAsync(cancellationToken);

    public Task<bool> HasMovementsAsync(Guid productId, CancellationToken cancellationToken) =>
        context.StockMovements.AnyAsync(m => m.ProductId == productId, cancellationToken);

    public async Task<PagedResult<StockMovement>> ListMovementsAsync(
        Guid stockItemId,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        // Matches the (StockItemId, OccurredAt) index.
        var query = context.StockMovements.AsNoTracking().Where(m => m.StockItemId == stockItemId);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(m => m.OccurredAt)
            .ThenByDescending(m => m.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<StockMovement>(items, page.Page, page.PageSize, total);
    }

    public void Add(StockItem item) => context.StockItems.Add(item);

    public void Remove(StockItem item) => context.StockItems.Remove(item);

    public void AddMovement(StockMovement movement) => context.StockMovements.Add(movement);
}
