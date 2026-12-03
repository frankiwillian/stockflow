using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence.Reports;

internal sealed class ReplenishmentReader(StockFlowDbContext context) : IReplenishmentReader
{
    private const string ProductFilter = "AND ProductId IN (SELECT CAST([value] AS uniqueidentifier) FROM OPENJSON(@ProductIds))";

    // One row per product and day with sales, or a single row without a day when nothing sold in the window.
    // OccurredAt keeps its offset, so it goes to UTC before losing the time.
    // Sales are stored as negative quantities. The sum is a bigint because a day of sales can go over an int.
    // The ids go as JSON because a query takes at most 2,100 parameters. The filter is only there when it is used,
    // so reading everything keeps its own plan.
    private static string SalesSql(string filter) =>
        $"""
        WITH FirstSales AS
        (
            SELECT ProductId, MIN(OccurredAt) AS FirstSaleAt
            FROM StockMovements
            WHERE TenantId = @TenantId AND [Type] = @SaleType {filter}
            GROUP BY ProductId
        ),
        SalesByDay AS
        (
            SELECT ProductId, utc.[Day], -SUM(CAST(Quantity AS bigint)) AS Quantity
            FROM StockMovements
            CROSS APPLY (SELECT CAST(SWITCHOFFSET(OccurredAt, '+00:00') AS date) AS [Day]) AS utc
            WHERE TenantId = @TenantId AND [Type] = @SaleType AND OccurredAt >= @Start AND OccurredAt < @End {filter}
            GROUP BY ProductId, utc.[Day]
        )
        SELECT f.ProductId, f.FirstSaleAt, d.[Day], d.Quantity
        FROM FirstSales AS f
        LEFT JOIN SalesByDay AS d ON d.ProductId = f.ProductId;
        """;

    // EF Core here: the formulas take the Product, with its value objects.
    public async Task<IReadOnlyList<ProductAvailability>> ListProductsAsync(
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken) =>
        await (productIds is null ? context.Products : context.Products.Where(product => productIds.Contains(product.Id)))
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
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken)
    {
        var parameters = new
        {
            SaleType = (byte)StockMovementType.Sale,
            Start = StartOfDay(firstDay),
            End = StartOfDay(lastDay.AddDays(1)),
            ProductIds = productIds is null ? null : JsonSerializer.Serialize(productIds),
        };

        var sql = SalesSql(filter: productIds is null ? string.Empty : ProductFilter);
        var rows = await context.QueryWithDapperAsync<SalesRow>(sql, parameters, cancellationToken);

        return [.. rows.GroupBy(row => (row.ProductId, row.FirstSaleAt), (key, days) => ToHistory(key.ProductId, key.FirstSaleAt, days))];
    }

    private static ProductSalesHistory ToHistory(Guid productId, DateTimeOffset firstSaleAt, IEnumerable<SalesRow> days) => new(
        productId,
        DateOnly.FromDateTime(firstSaleAt.UtcDateTime),
        [.. days.Where(row => row.Day is not null).Select(row => new DailySales(DateOnly.FromDateTime(row.Day!.Value), row.Quantity!.Value))]);

    private static DateTimeOffset StartOfDay(DateOnly day) => new(day, TimeOnly.MinValue, TimeSpan.Zero);

    private sealed record SalesRow(Guid ProductId, DateTimeOffset FirstSaleAt, DateTime? Day, long? Quantity);
}
