using StockFlow.Application.Common;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Stock;

public interface IStockRepository
{
    Task<StockItem?> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken);

    Task<bool> HasMovementsAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Movements of one stock item, newest first.</summary>
    Task<PagedResult<StockMovement>> ListMovementsAsync(Guid stockItemId, PageRequest page, CancellationToken cancellationToken);

    void Add(StockItem item);

    void Remove(StockItem item);

    void AddMovement(StockMovement movement);
}
