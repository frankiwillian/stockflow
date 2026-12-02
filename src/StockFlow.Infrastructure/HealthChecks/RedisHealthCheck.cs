using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace StockFlow.Infrastructure.HealthChecks;

/// <summary>Healthy when Redis answers a PING.</summary>
/// <remarks>Opens a short-lived connection; the cache story (S4-03) will share one multiplexer.</remarks>
internal sealed class RedisHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public const string ConnectionStringName = "Redis";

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
            options.ConnectTimeout = 3000;
            options.AbortOnConnectFail = true;
            options.ClientName = "stockflow-health";

            await using var connection = await ConnectionMultiplexer.ConnectAsync(options);
            var latency = await connection.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy($"PING {latency.TotalMilliseconds:F0} ms");
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException or ArgumentException)
        {
            return HealthCheckResult.Unhealthy("Cannot connect to Redis.", exception);
        }
    }
}
