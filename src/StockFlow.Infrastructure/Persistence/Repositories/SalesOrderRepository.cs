using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Sales;
using StockFlow.Domain.Sales;
using StockFlow.Infrastructure.Persistence.Configurations;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class SalesOrderRepository(StockFlowDbContext context) : ISalesOrderRepository
{
    // Not composable: SQL Server does not allow NEXT VALUE FOR inside the subquery EF would wrap it in.
    private const string NextNumberSql = $"SELECT NEXT VALUE FOR [{SalesOrderConfiguration.NumberSequence}] AS [Value]";

    // The owned items are loaded with the order.
    public Task<SalesOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.SalesOrders.SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<IReadOnlyList<SalesOrder>> ListPendingReservationAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        await context.SalesOrders
            .Where(o => o.Status == SalesOrderStatus.Created || o.Status == SalesOrderStatus.AwaitingStock)
            .Where(o => o.Items.Any(i => productIds.Contains(i.ProductId)))
            .OrderBy(o => o.Number)
            .ToListAsync(cancellationToken);

    public async Task<int> NextNumberAsync(CancellationToken cancellationToken)
    {
        var values = await context.Database.SqlQueryRaw<int>(NextNumberSql).ToListAsync(cancellationToken);
        return values.Single();
    }

    public void Add(SalesOrder order) => context.SalesOrders.Add(order);
}
