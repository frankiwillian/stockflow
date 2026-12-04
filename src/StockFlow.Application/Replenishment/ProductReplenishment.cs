using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

/// <summary>A product with its replenishment levels and the demand behind them.</summary>
internal sealed record ProductReplenishment(
    Product Product,
    int OnHand,
    int Available,
    ReplenishmentLevels Levels,
    DailyDemand Demand)
{
    public ReplenishmentStatus Status => Levels.StatusFor(Available);
}

internal static class ReplenishmentReaderExtensions
{
    /// <summary>
    /// The levels as of today. Everyone who needs them comes through here, so the purchase suggestion
    /// and the replenishment list never disagree.
    /// </summary>
    /// <param name="reader">Reads the products and their sales.</param>
    /// <param name="productIds">Products to calculate, or null for all of them.</param>
    /// <param name="parameters">Costs behind the economic order quantity.</param>
    /// <param name="clock">Says what day is today (UTC).</param>
    /// <param name="cancellationToken">Cancels the queries.</param>
    public static async Task<IReadOnlyList<ProductReplenishment>> CalculateAsync(
        this IReplenishmentReader reader,
        IReadOnlyCollection<Guid>? productIds,
        ReplenishmentParameters parameters,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        // UTC and not Brasília, because the reader groups the sales by UTC day. The two have to change together.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var products = await reader.ListProductsAsync(productIds, cancellationToken);
        var sales = await reader.ListSalesAsync(
            today.AddDays(-DailyDemand.WindowDays), today.AddDays(-1), productIds, cancellationToken);
        var salesByProduct = sales.ToDictionary(history => history.ProductId);

        return [.. products.Select(stock =>
        {
            var history = salesByProduct.GetValueOrDefault(stock.Product.Id);
            var demand = DailyDemand.Estimate(
                history?.Sales ?? [], history?.FirstSaleOn, today, stock.Product.ManualDailyDemand);

            return new ProductReplenishment(
                stock.Product,
                stock.OnHand,
                stock.Available,
                ReplenishmentCalculator.Calculate(stock.Product, demand, parameters),
                demand);
        })];
    }
}
