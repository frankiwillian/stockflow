using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;
using StockFlow.Infrastructure.Messaging;

namespace StockFlow.Infrastructure.HealthChecks;

/// <summary>Healthy when an AMQP connection to the broker can be opened.</summary>
internal sealed class RabbitMqHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connectionString = configuration.GetConnectionString(RabbitMqConnection.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return HealthCheckResult.Unhealthy($"Not configured: set 'ConnectionStrings:{RabbitMqConnection.ConnectionStringName}'.");
        }

        try
        {
            var factory = new ConnectionFactory
            {
                Uri = new Uri(connectionString),
                RequestedConnectionTimeout = TimeSpan.FromSeconds(2),
                AutomaticRecoveryEnabled = false,
                ClientProvidedName = "stockflow-health",
            };

            await using var connection = await factory.CreateConnectionAsync(cancellationToken);

            // Close cleanly so the broker does not log an abrupt disconnect for every probe.
            await connection.CloseAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Cannot connect to RabbitMQ.", exception);
        }
    }
}
