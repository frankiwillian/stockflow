using Microsoft.Extensions.Diagnostics.HealthChecks;
using StockFlow.Infrastructure.Caching;

namespace StockFlow.Infrastructure.HealthChecks;

/// <summary>Healthy when Redis answers a PING. Without it the system is only slower, so the failure is Degraded.</summary>
internal sealed class RedisHealthCheck(RedisConnection redis) : IHealthCheck
{
    // Must fit in the timeout of the check.
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(2);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!redis.IsConfigured)
        {
            return new HealthCheckResult(
                context.Registration.FailureStatus,
                $"Not configured: set 'ConnectionStrings:{RedisConnection.ConnectionStringName}'. The queries go to the database.");
        }

        try
        {
            var database = await redis.GetDatabaseAsync(ConnectTimeout, cancellationToken);
            var latency = await database.PingAsync().WaitAsync(cancellationToken);
            return HealthCheckResult.Healthy($"PING {latency.TotalMilliseconds:F0} ms");
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return new HealthCheckResult(
                context.Registration.FailureStatus, "Cannot connect to Redis. The queries go to the database.", exception);
        }
    }
}
