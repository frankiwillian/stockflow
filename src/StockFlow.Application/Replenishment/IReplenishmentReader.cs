using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

/// <summary>Reads what the replenishment formulas need, for every product at once or for some of them.</summary>
public interface IReplenishmentReader
{
    /// <summary>Products with their available balance, in no particular order. Unknown products are left out.</summary>
    /// <param name="productIds">Products to read, or null for all of them.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<ProductAvailability>> ListProductsAsync(
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken);

    /// <summary>Sales history of the products that sold at least once, in no particular order.</summary>
    /// <param name="firstDay">First day (UTC) of the window.</param>
    /// <param name="lastDay">Last day (UTC) of the window, which counts in full.</param>
    /// <param name="productIds">Products to read, or null for all of them.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<ProductSalesHistory>> ListSalesAsync(
        DateOnly firstDay,
        DateOnly lastDay,
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken);
}

/// <summary>A product and what can be sold of it now.</summary>
/// <param name="Product">Product, read only.</param>
/// <param name="OnHand">Units in the warehouse, the reserved ones included.</param>
/// <param name="Reserved">Units that belong to orders not shipped yet.</param>
public sealed record ProductAvailability(Product Product, int OnHand, int Reserved)
{
    public int Available => OnHand - Reserved;
}

/// <summary>What one product sold, day by day.</summary>
/// <param name="ProductId">Product.</param>
/// <param name="FirstSaleOn">Day (UTC) of the first sale ever, even out of the window.</param>
/// <param name="Sales">Sales of the window by day (UTC). Days without sales are left out.</param>
public sealed record ProductSalesHistory(Guid ProductId, DateOnly FirstSaleOn, IReadOnlyList<DailySales> Sales);
