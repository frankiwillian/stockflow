using StockFlow.Application.Common;
using StockFlow.Domain.Products;

namespace StockFlow.Application.Products;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> SkuExistsAsync(Sku sku, CancellationToken cancellationToken);

    /// <summary>Products ordered by SKU, optionally filtered by a text contained in the SKU or the name.</summary>
    Task<PagedResult<Product>> ListAsync(string? search, PageRequest page, CancellationToken cancellationToken);

    void Add(Product product);

    void Remove(Product product);
}
