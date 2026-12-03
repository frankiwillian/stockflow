using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Stock;

namespace StockFlow.Application.Products;

/// <summary>
/// Deletes a product. Only products that never moved stock and have no approved purchase can go:
/// movements are an audit trail, and approved goods may be on their way. Other suggestions go with the product.
/// </summary>
public sealed record DeleteProductCommand(Guid Id) : ICommand, IInvalidatesCache
{
    public IReadOnlyCollection<string> InvalidatedCacheGroups => [CacheGroups.Catalog, CacheGroups.AbcReport];
}

internal sealed class DeleteProductHandler(
    IProductRepository products,
    IStockRepository stock,
    IPurchaseSuggestionRepository suggestions,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteProductCommand>
{
    public async Task<Unit> HandleAsync(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        var product = await products.GetRequiredAsync(request.Id, cancellationToken);

        // Load the stock item before checking movements: a movement saved in between changes the
        // item's rowversion, so the delete fails as a concurrency conflict (409) instead of slipping through.
        var item = await stock.GetByProductIdAsync(request.Id, cancellationToken);

        if (await stock.HasMovementsAsync(request.Id, cancellationToken))
        {
            throw ProductErrors.HasMovements();
        }

        if (await suggestions.HasApprovedAsync(request.Id, cancellationToken))
        {
            throw ProductErrors.HasApprovedPurchase();
        }

        if (item is not null)
        {
            stock.Remove(item);
        }

        products.Remove(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
