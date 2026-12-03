using StockFlow.Application.Common;
using StockFlow.Domain.Products;

namespace StockFlow.Application.Products;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> SkuExistsAsync(Sku sku, CancellationToken cancellationToken);

    /// <summary>Products ordered by SKU, optionally filtered by part of the name or the exact SKU.</summary>
    Task<PagedResult<Product>> ListAsync(string? search, PageRequest page, CancellationToken cancellationToken);

    /// <summary>The products with these ids, read only. Unknown ids are left out.</summary>
    Task<IReadOnlyList<Product>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    void Add(Product product);

    void Remove(Product product);
}

internal static class ProductRepositoryExtensions
{
    public static async Task<Product> GetRequiredAsync(this IProductRepository products, Guid id, CancellationToken cancellationToken) =>
        await products.GetByIdAsync(id, cancellationToken) ?? throw ProductErrors.NotFound(id);
}
