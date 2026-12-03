using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Domain.Common;
using StockFlow.Domain.Products;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class ProductRepository(StockFlowDbContext context) : IProductRepository
{
    public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Products.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<bool> SkuExistsAsync(Sku sku, CancellationToken cancellationToken) =>
        context.Products.AnyAsync(p => p.Sku == sku, cancellationToken);

    public async Task<PagedResult<Product>> ListAsync(string? search, PageRequest page, CancellationToken cancellationToken)
    {
        var query = context.Products.AsNoTracking();

        if (search is not null)
        {
            // The SKU is a converted value object, so EF can only compare it as a whole: exact SKU or part of the name.
            var sku = TryCreateSku(search);
            query = query.Where(p => p.Name.Contains(search) || (sku != null && p.Sku == sku));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.Sku)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Product>(items, page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<Product>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await context.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);

    public void Add(Product product) => context.Products.Add(product);

    public void Remove(Product product) => context.Products.Remove(product);

    private static Sku? TryCreateSku(string value)
    {
        try
        {
            return Sku.Create(value);
        }
        catch (DomainException)
        {
            return null;
        }
    }
}
