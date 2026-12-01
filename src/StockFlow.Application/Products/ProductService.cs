using StockFlow.Application.Common;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Products;

public sealed class ProductService(IProductRepository products, IStockRepository stock, IUnitOfWork unitOfWork)
{
    /// <summary>Creates the product and its stock item (zero balance) in one save.</summary>
    public async Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var sku = Sku.Create(request.Sku);
        if (await products.SkuExistsAsync(sku, cancellationToken))
        {
            throw ProductErrors.DuplicateSku(sku);
        }

        var product = Product.Create(
            sku,
            request.Name,
            request.UnitCost,
            request.LeadTimeDays,
            ToServiceLevel(request.ServiceLevel),
            request.PackMultiple ?? 1,
            request.ManualDailyDemand);

        products.Add(product);
        stock.Add(StockItem.Create(product.Id));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductResponse.From(product);
    }

    public async Task<ProductResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ProductResponse.From(await GetProductAsync(id, cancellationToken));

    public async Task<PagedResult<ProductResponse>> ListAsync(string? search, PageRequest page, CancellationToken cancellationToken)
    {
        var result = await products.ListAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), page, cancellationToken);
        return result.Map(ProductResponse.From);
    }

    public async Task<ProductResponse> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var product = await GetProductAsync(id, cancellationToken);

        product.Update(
            request.Name,
            request.UnitCost,
            request.LeadTimeDays,
            ToServiceLevel(request.ServiceLevel),
            request.PackMultiple ?? 1,
            request.ManualDailyDemand);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductResponse.From(product);
    }

    /// <summary>Only products that never moved stock can be deleted: movements are an audit trail.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await GetProductAsync(id, cancellationToken);

        // Load the stock item before checking movements: a movement saved in between changes the
        // item's rowversion, so the delete fails as a concurrency conflict (409) instead of slipping through.
        var item = await stock.GetByProductIdAsync(id, cancellationToken);

        if (await stock.HasMovementsAsync(id, cancellationToken))
        {
            throw ProductErrors.HasMovements();
        }

        if (item is not null)
        {
            stock.Remove(item);
        }

        products.Remove(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static ServiceLevel ToServiceLevel(decimal? percentage) =>
        percentage is { } value ? ServiceLevel.FromPercentage(value) : ServiceLevel.Default;

    private async Task<Product> GetProductAsync(Guid id, CancellationToken cancellationToken) =>
        await products.GetByIdAsync(id, cancellationToken) ?? throw ProductErrors.NotFound(id);
}
