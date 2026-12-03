using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Persistence;

/// <summary>What the Api does with the database when it starts in Development, while others, such as the Worker, connect to it.</summary>
public sealed class DatabaseCreationTests(SqlServerFixture server)
{
    private readonly SqlConnectionStringBuilder _database =
        new(server.ConnectionString) { InitialCatalog = $"Stock]Flow-{Guid.NewGuid():N}", Pooling = false };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task MigrateAsync()
    {
        await using var services = new ServiceCollection()
            .AddDbContext<StockFlowDbContext>(options => options.UseSqlServer(_database.ConnectionString, sql => sql.EnableRetryOnFailure()))
            .AddScoped<StockFlow.Application.Common.TenantContext>()
            .BuildServiceProvider();

        // Waiting for the others to leave takes a minute and then fails.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        limit.CancelAfter(TimeSpan.FromSeconds(40));
        await services.MigrateDatabaseAsync(limit.Token);
    }

    private async Task<T> ScalarAsync<T>(string sql, string? database = null)
    {
        var connectionString = new SqlConnectionStringBuilder(_database.ConnectionString) { InitialCatalog = database ?? _database.InitialCatalog };
        await using var connection = new SqlConnection(connectionString.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@name", _database.InitialCatalog);
        return (T)(await command.ExecuteScalarAsync(Ct))!;
    }

    private async Task ShouldBeReadyAsync()
    {
        (await ScalarAsync<bool>("SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = @name")).ShouldBeTrue();
        (await ScalarAsync<int>("SELECT COUNT(*) FROM Products")).ShouldBe(0);
    }

    [Fact]
    public async Task NewDatabase_WithOthersConnectingAllTheTime_ShouldBeCreated()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var others = Enumerable.Range(0, 8).Select(_ => Task.Run(() => ConnectAndStayAsync(stop.Token), Ct)).ToList();

        try
        {
            await MigrateAsync();
        }
        finally
        {
            await stop.CancelAsync();
            (await Task.WhenAll(others)).Sum().ShouldBePositive("Nobody connected, so the test proves nothing.");
        }

        await ShouldBeReadyAsync();
    }

    // Like the Worker: fails until the database exists, then keeps the connection, and connects again when it loses it.
    private async Task<int> ConnectAndStayAsync(CancellationToken stop)
    {
        // Without it, the client itself waits 10 s before it tries again.
        var impatient = new SqlConnectionStringBuilder(_database.ConnectionString) { ConnectRetryCount = 0 }.ConnectionString;
        var connected = 0;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var connection = new SqlConnection(impatient);
                await connection.OpenAsync(stop);
                connected++;
                while (true)
                {
                    await using var command = new SqlCommand("SELECT 1", connection);
                    await command.ExecuteScalarAsync(stop);
                    await Task.Delay(50, stop);
                }
            }
            catch (Exception exception) when (exception is SqlException or InvalidOperationException or OperationCanceledException)
            {
            }
        }

        return connected;
    }

    [Fact]
    public async Task DatabaseLeftWithoutTheSetting_ShouldBeFixedEvenInUse()
    {
        await MigrateAsync();
        await ScalarAsync<int>(
            "DECLARE @sql nvarchar(max) = N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET READ_COMMITTED_SNAPSHOT OFF WITH ROLLBACK IMMEDIATE'; EXEC(@sql); SELECT 1",
            "master");
        await using var other = new SqlConnection(_database.ConnectionString);
        await other.OpenAsync(Ct);

        await MigrateAsync();

        await ShouldBeReadyAsync();
    }

    [Fact]
    public async Task DatabaseAlreadyRight_ShouldNotDisconnectAnybody()
    {
        await MigrateAsync();
        await using var other = new SqlConnection(_database.ConnectionString);
        await other.OpenAsync(Ct);

        await MigrateAsync();

        await using var command = new SqlCommand("SELECT 1", other);
        (await command.ExecuteScalarAsync(Ct)).ShouldBe(1);
    }
}
