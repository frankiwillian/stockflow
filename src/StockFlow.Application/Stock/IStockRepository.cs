using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Stock;

public interface IStockRepository
{
    Task<StockItem?> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Stock items of the given products, tracked for changes. Unknown products are left out.</summary>
    Task<IReadOnlyList<StockItem>> ListByProductIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);

    Task<bool> HasMovementsAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Movements of one stock item, newest first.</summary>
    Task<PagedResult<StockMovement>> ListMovementsAsync(Guid stockItemId, PageRequest page, CancellationToken cancellationToken);

    void Add(StockItem item);

    void Remove(StockItem item);

    void AddMovement(StockMovement movement);
}

internal static class StockRepositoryExtensions
{
    // Every product gets its stock item on creation, so a missing item means a missing product.
    public static async Task<StockItem> GetRequiredByProductIdAsync(
        this IStockRepository stock,
        Guid productId,
        CancellationToken cancellationToken) =>
        await stock.GetByProductIdAsync(productId, cancellationToken) ?? throw ProductErrors.NotFound(productId);
}
