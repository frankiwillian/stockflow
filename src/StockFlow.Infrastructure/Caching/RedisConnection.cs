using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace StockFlow.Infrastructure.Caching;

/// <summary>
/// The connection to Redis of the whole process, opened on the first use. It reconnects by itself, and while there is
/// no connection a command fails at once instead of waiting in a line.
/// </summary>
internal sealed class RedisConnection : IAsyncDisposable
{
    public const string ConnectionStringName = "Redis";

    /// <summary>The longest a request waits for a command. Past it, the database is the better choice. The wait itself
    /// has this limit, because the client only checks its own about once a second.</summary>
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromMilliseconds(500);

    private const int ConnectTimeoutMilliseconds = 2000;

    private readonly string? _connectionString;
    private readonly Lazy<Task<ConnectionMultiplexer>> _connection;

    public RedisConnection(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString(ConnectionStringName);

        // Task.Run because the client resolves names and opens sockets before its first await.
        _connection = new(() => Task.Run(() => ConnectAsync(_connectionString!)));
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_connectionString);

    /// <summary>Starts to connect without waiting, so the first query already finds the connection.</summary>
    public void Open()
    {
        if (IsConfigured)
        {
            _ = _connection.Value;
        }
    }

    /// <exception cref="TimeoutException">The first connection is taking longer than <paramref name="timeout"/>.</exception>
    public async Task<IDatabase> GetDatabaseAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        (await _connection.Value.WaitAsync(timeout, cancellationToken)).GetDatabase();

    public async ValueTask DisposeAsync()
    {
        if (!_connection.IsValueCreated)
        {
            return;
        }

        try
        {
            await (await _connection.Value).DisposeAsync();
        }
#pragma warning disable CA1031 // It never connected, so there is nothing to close.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private static async Task<ConnectionMultiplexer> ConnectAsync(string connectionString)
    {
        var options = ConfigurationOptions.Parse(connectionString);
        options.ClientName = "stockflow";
        options.AbortOnConnectFail = false;
        options.ConnectRetry = 1;
        options.ConnectTimeout = ConnectTimeoutMilliseconds;
        options.AsyncTimeout = (int)CommandTimeout.TotalMilliseconds;
        options.SyncTimeout = (int)CommandTimeout.TotalMilliseconds;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        options.ReconnectRetryPolicy = new LinearRetry(ConnectTimeoutMilliseconds);
        return await ConnectionMultiplexer.ConnectAsync(options);
    }
}
