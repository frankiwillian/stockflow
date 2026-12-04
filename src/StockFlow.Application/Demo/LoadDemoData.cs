using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;

namespace StockFlow.Application.Demo;

/// <summary>
/// Fills the company with made-up products and six months of sales, in one save. It does nothing, and returns false,
/// when the company has any product.
/// </summary>
public sealed record LoadDemoDataCommand : ICommand<bool>, IInvalidatesCache
{
    public IReadOnlyCollection<string> InvalidatedCacheGroups => [CacheGroups.Catalog, CacheGroups.AbcReport];
}

// No events: the sales are in the past, and the Worker would suggest purchases that were already decided.
internal sealed class LoadDemoDataHandler(
    IProductRepository products,
    IStockRepository stock,
    ISalesOrderRepository orders,
    IPurchaseSuggestionRepository suggestions,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<LoadDemoDataCommand, bool>
{
    public async Task<bool> HandleAsync(LoadDemoDataCommand request, CancellationToken cancellationToken)
    {
        var existing = await products.ListAsync(search: null, new PageRequest(1, 1), cancellationToken);
        if (existing.TotalCount > 0)
        {
            return false;
        }

        var numbers = new List<int>(DemoScenario.OrderCount);
        while (numbers.Count < DemoScenario.OrderCount)
        {
            numbers.Add(await orders.NextNumberAsync(cancellationToken));
        }

        var scenario = DemoScenario.Create(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), numbers);

        foreach (var product in scenario.Products)
        {
            products.Add(product);
        }

        foreach (var item in scenario.Stock)
        {
            stock.Add(item);
        }

        foreach (var movement in scenario.Movements)
        {
            stock.AddMovement(movement);
        }

        foreach (var order in scenario.Orders)
        {
            orders.Add(order);
        }

        foreach (var suggestion in scenario.Suggestions)
        {
            suggestions.Add(suggestion);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
