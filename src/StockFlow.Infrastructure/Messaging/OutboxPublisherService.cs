using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>
/// Keeps the outbox moving. With the broker or the database down it keeps trying, and the events wait in the table.
/// </summary>
internal sealed class OutboxPublisherService(
    IServiceScopeFactory scopes,
    OutboxOptions options,
    TimeProvider clock,
    ILogger<OutboxPublisherService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextCleanup = DateTimeOffset.MinValue;

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = options.PollingInterval;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<OutboxProcessor>();

                if (await processor.PublishPendingAsync(stoppingToken))
                {
                    continue;
                }

                if (clock.GetUtcNow() >= nextCleanup)
                {
                    await processor.DeleteOldAsync(stoppingToken);
                    nextCleanup = clock.GetUtcNow() + options.CleanupInterval;
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                delay = options.RetryDelay;
                OutboxLog.Failed(logger, delay.TotalSeconds, exception);
            }

            await Task.Delay(delay, stoppingToken);
        }
    }
}

internal static partial class OutboxLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The outbox could not be processed. Its events are kept. Trying again in {DelaySeconds} s")]
    public static partial void Failed(ILogger logger, double delaySeconds, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Published {EventType} {EventId} (correlation id {CorrelationId})")]
    public static partial void Published(ILogger logger, string eventType, Guid eventId, string? correlationId);
}
