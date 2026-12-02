using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence.Reports;

internal sealed class ReplenishmentReader(StockFlowDbContext context) : IReplenishmentReader
{
    // One row per product and day with sales, or a single row without a day when nothing sold in the window.
    // OccurredAt keeps its offset, so it goes to UTC before losing the time.
    // Sales are stored as negative quantities. The sum is a bigint because a day of sales can go over an int.
    private const string SalesSql =
        """
        WITH FirstSales AS
        (
            SELECT ProductId, MIN(OccurredAt) AS FirstSaleAt
            FROM StockMovements
            WHERE [Type] = @SaleType
            GROUP BY ProductId
        ),
        SalesByDay AS
        (
            SELECT ProductId, utc.[Day], -SUM(CAST(Quantity AS bigint)) AS Quantity
            FROM StockMovements
            CROSS APPLY (SELECT CAST(SWITCHOFFSET(OccurredAt, '+00:00') AS date) AS [Day]) AS utc
            WHERE [Type] = @SaleType AND OccurredAt >= @Start AND OccurredAt < @End
            GROUP BY ProductId, utc.[Day]
        )
        SELECT f.ProductId, f.FirstSaleAt, d.[Day], d.Quantity
        FROM FirstSales AS f
        LEFT JOIN SalesByDay AS d ON d.ProductId = f.ProductId;
        """;

    // EF Core here: the formulas take the Product, with its value objects.
    public async Task<IReadOnlyList<ProductAvailability>> ListProductsAsync(CancellationToken cancellationToken) =>
        await context.Products
            .AsNoTracking()
            .Join(
                context.StockItems,
                product => product.Id,
                item => item.ProductId,
                (product, item) => new ProductAvailability(product, item.OnHand - item.Reserved))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProductSalesHistory>> ListSalesAsync(
        DateOnly firstDay,
        DateOnly lastDay,
        CancellationToken cancellationToken)
    {
        var parameters = new
        {
            SaleType = (byte)StockMovementType.Sale,
            Start = StartOfDay(firstDay),
            End = StartOfDay(lastDay.AddDays(1)),
        };

        var rows = await context.QueryWithDapperAsync<SalesRow>(SalesSql, parameters, cancellationToken);

        return [.. rows.GroupBy(row => (row.ProductId, row.FirstSaleAt), (key, days) => ToHistory(key.ProductId, key.FirstSaleAt, days))];
    }

    private static ProductSalesHistory ToHistory(Guid productId, DateTimeOffset firstSaleAt, IEnumerable<SalesRow> days) => new(
        productId,
        DateOnly.FromDateTime(firstSaleAt.UtcDateTime),
        [.. days.Where(row => row.Day is not null).Select(row => new DailySales(DateOnly.FromDateTime(row.Day!.Value), row.Quantity!.Value))]);

    private static DateTimeOffset StartOfDay(DateOnly day) => new(day, TimeOnly.MinValue, TimeSpan.Zero);

    private sealed record SalesRow(Guid ProductId, DateTimeOffset FirstSaleAt, DateTime? Day, long? Quantity);
}
