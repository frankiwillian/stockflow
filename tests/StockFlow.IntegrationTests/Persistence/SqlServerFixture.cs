using Microsoft.EntityFrameworkCore;
using StockFlow.Infrastructure.Persistence;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(StockFlow.IntegrationTests.Persistence.SqlServerFixture))]

namespace StockFlow.IntegrationTests.Persistence;

/// <summary>
/// One SQL Server container (same image as docker-compose.yml) for the whole test assembly,
/// with the migrations applied once. Tests share the database, so each one uses its own data.
/// Requires Docker running.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public string ConnectionString => _container.GetConnectionString();

    public StockFlowDbContext CreateContext(Guid? companyId = null) => TestCompanies.CreateContext(ConnectionString, companyId);

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await TestCompanies.CreateAsync(ConnectionString);
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
