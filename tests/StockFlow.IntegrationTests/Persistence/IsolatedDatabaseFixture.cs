using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Persistence;

/// <summary>
/// A database of its own in the shared container, for classes whose result depends on every row of it.
/// A report reads all products, so data from other tests would change it.
/// </summary>
public sealed class IsolatedDatabaseFixture(SqlServerFixture server) : IAsyncLifetime
{
    public string ConnectionString { get; } =
        new SqlConnectionStringBuilder(server.ConnectionString) { InitialCatalog = $"StockFlow-{Guid.NewGuid():N}" }.ConnectionString;

    public StockFlowDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<StockFlowDbContext>().UseSqlServer(ConnectionString).Options);

    public async ValueTask InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    // The database goes away with the container.
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
