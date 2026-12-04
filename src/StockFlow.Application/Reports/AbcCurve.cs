using StockFlow.Application.Common;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Products;

namespace StockFlow.Application.Reports;

/// <summary>The ABC curve of every product of the company, and the sales it came from.</summary>
internal sealed record AbcCurve(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<ProductSales> Sales,
    IReadOnlyList<AbcClassification> Items);

internal static class AbcReportReaderExtensions
{
    private const int PeriodMonths = 12;

    /// <summary>
    /// The curve of the last 12 months. Everyone who needs a class comes through here, so the report and the
    /// nightly recalculation never disagree.
    /// </summary>
    public static async Task<AbcCurve> ClassifyAsync(this IAbcReportReader reader, TimeProvider clock, CancellationToken cancellationToken)
    {
        // Today counts, unlike in the daily demand: this is a sum, so a day that is not over distorts nothing.
        var to = BrasiliaDay.Today(clock);
        var from = to.AddMonths(-PeriodMonths).AddDays(1);

        var sales = await reader.ListSalesAsync(from, to, cancellationToken);
        var items = AbcClassifier.Classify(
            [.. sales.Select(product => new ProductConsumption(product.ProductId, Sku.Create(product.Sku), product.ConsumptionValue))]);

        return new AbcCurve(from, to, sales, items);
    }
}
