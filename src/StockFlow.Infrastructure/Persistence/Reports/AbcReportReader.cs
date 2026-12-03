using StockFlow.Application.Reports;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence.Reports;

internal sealed class AbcReportReader(StockFlowDbContext context) : IAbcReportReader
{
    // Aggregates before the join, so the join reads one row per product instead of one per sale.
    // Sales are stored as negative quantities. The sum is a bigint because a year of sales can go over an int.
    private const string Sql =
        """
        WITH Sales AS
        (
            SELECT ProductId, -SUM(CAST(Quantity AS bigint)) AS QuantitySold
            FROM StockMovements
            WHERE TenantId = @TenantId AND [Type] = @SaleType AND OccurredAt >= @Start AND OccurredAt < @End
            GROUP BY ProductId
        )
        SELECT
            p.Id AS ProductId,
            p.Sku,
            p.Name,
            p.UnitCost,
            COALESCE(s.QuantitySold, 0) AS QuantitySold,
            COALESCE(s.QuantitySold, 0) * p.UnitCost AS ConsumptionValue
        FROM Products AS p
        LEFT JOIN Sales AS s ON s.ProductId = p.Id
        WHERE p.TenantId = @TenantId;
        """;

    public Task<IReadOnlyList<ProductSales>> ListSalesAsync(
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

        return context.QueryWithDapperAsync<ProductSales>(Sql, parameters, cancellationToken);
    }

    private static DateTimeOffset StartOfDay(DateOnly day) => new(day, TimeOnly.MinValue, TimeSpan.Zero);
}
