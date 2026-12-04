namespace StockFlow.Application.Reports;

public interface IAbcReportReader
{
    /// <summary>
    /// Sales of every product in the period, in no particular order. Products that did not sell come with zero.
    /// </summary>
    /// <param name="firstDay">First day of the period, in Brasília.</param>
    /// <param name="lastDay">Last day of the period, in Brasília, which counts in full.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<IReadOnlyList<ProductSales>> ListSalesAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);
}

/// <summary>What one product sold in a period.</summary>
/// <param name="ProductId">Product.</param>
/// <param name="Sku">SKU of the product.</param>
/// <param name="Name">Name of the product.</param>
/// <param name="UnitCost">Current unit cost, not the one at the time of each sale.</param>
/// <param name="QuantitySold">Units shipped in sales orders.</param>
/// <param name="ConsumptionValue">Quantity sold × unit cost.</param>
public sealed record ProductSales(
    Guid ProductId,
    string Sku,
    string Name,
    decimal UnitCost,
    long QuantitySold,
    decimal ConsumptionValue);
