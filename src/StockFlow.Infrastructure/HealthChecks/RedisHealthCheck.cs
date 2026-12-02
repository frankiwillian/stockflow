using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace StockFlow.Infrastructure.HealthChecks;

/// <summary>Healthy when Redis answers a PING.</summary>
/// <remarks>Opens a short-lived connection; the cache story (S4-03) will share one multiplexer.</remarks>
internal sealed class RedisHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public const string ConnectionStringName = "Redis";

    // The client does not take a CancellationToken, so its own limits must fit in the check timeout.
    private const int TimeoutMilliseconds = 2000;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return HealthCheckResult.Unhealthy($"Not configured: set 'ConnectionStrings:{ConnectionStringName}'.");
        }

        try
        {
            var options = ConfigurationOptions.Parse(connectionString);
            options.ConnectTimeout = TimeoutMilliseconds;
            options.AsyncTimeout = TimeoutMilliseconds;
            options.SyncTimeout = TimeoutMilliseconds;
            options.ConnectRetry = 1;
            options.AbortOnConnectFail = true;
            options.ClientName = "stockflow-health";

            await using var connection = await ConnectionMultiplexer.ConnectAsync(options);
            cancellationToken.ThrowIfCancellationRequested();

            var latency = await connection.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy($"PING {latency.TotalMilliseconds:F0} ms");
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Cannot connect to Redis.", exception);
        }
    }
}
