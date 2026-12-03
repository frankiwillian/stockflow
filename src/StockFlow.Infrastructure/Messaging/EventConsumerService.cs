using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>
/// Runs every registered consumer. Declares the exchange and the queues, consumes until the connection
/// is lost, and starts over. With the broker down it keeps trying, so the order of startup does not matter.
/// </summary>
internal sealed class EventConsumerService(
    [FromKeyedServices(RabbitMqConnection.Consuming)] RabbitMqConnection connection,
    RabbitMqSender sender,
    IEnumerable<EventSubscription> subscriptions,
    RabbitMqOptions options,
    IServiceProvider services,
    ILogger<EventConsumerService> logger) : BackgroundService
{
    public const string RetriesHeader = "x-stockflow-retries";
    public const string ErrorHeader = "x-stockflow-error";

    // Messages each consumer holds at a time. They are handled one by one, in order.
    private const ushort Prefetch = 10;

    // How long a stop waits for the message being handled. Below the 30 s the host gives to a shutdown.
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(20);

    private readonly IReadOnlyList<EventSubscription> _subscriptions = [.. subscriptions];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                await ConsumeUntilDisconnectedAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                ConsumerLog.Stopped(logger, options.ReconnectDelay.TotalSeconds, exception);
            }

            await Task.Delay(options.ReconnectDelay, stoppingToken);
        }
    }

    private async Task ConsumeUntilDisconnectedAsync(CancellationToken stoppingToken)
    {
        var current = await connection.GetAsync(stoppingToken);

        // Completed when this round is over, for any reason. No message starts after that.
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        current.ConnectionShutdownAsync += OnShutdownAsync;

        var consumers = new List<ActiveConsumer>();
        try
        {
            await using (var setup = await current.CreateChannelAsync(cancellationToken: stoppingToken))
            {
                await RabbitMqTopology.DeclareExchangeAsync(setup, stoppingToken);
                foreach (var subscription in _subscriptions)
                {
                    await RabbitMqTopology.DeclareQueuesAsync(setup, subscription, options.RetryDelays, stoppingToken);
                }
            }

            // One channel per consumer, so a slow one does not hold the others.
            foreach (var subscription in _subscriptions)
            {
                var channel = await current.CreateChannelAsync(cancellationToken: stoppingToken);
                var consumer = new ActiveConsumer(channel);
                consumers.Add(consumer);
                channel.ChannelShutdownAsync += OnShutdownAsync;
                await StartConsumerAsync(consumer, subscription, ended, stoppingToken);
            }

            // The connection may have dropped before the event above was attached.
            if (!current.IsOpen)
            {
                throw new InvalidOperationException("The connection to RabbitMQ was lost during startup.");
            }

            ConsumerLog.Consuming(logger, _subscriptions.Count);
            await ended.Task.WaitAsync(stoppingToken);
        }
        finally
        {
            ended.TrySetCanceled(CancellationToken.None);
            current.ConnectionShutdownAsync -= OnShutdownAsync;

            foreach (var consumer in consumers)
            {
                consumer.Channel.ChannelShutdownAsync -= OnShutdownAsync;
            }

            await Task.WhenAll(consumers.Select(CloseAsync));
        }

        Task OnShutdownAsync(object source, ShutdownEventArgs args)
        {
            ended.TrySetException(new InvalidOperationException($"RabbitMQ closed the connection: {args.ReplyText}"));
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Waits for the message being handled, so that it is acknowledged, and closes the channel. The messages
    /// that were only waiting go back to the queue.
    /// </summary>
    private async Task CloseAsync(ActiveConsumer consumer)
    {
        try
        {
            if (await consumer.Busy.WaitAsync(DrainTimeout))
            {
                consumer.Busy.Release();
            }

            await consumer.Channel.DisposeAsync();
        }
        catch (Exception exception)
        {
            // One channel that fails to close must not leave the others open.
            ConsumerLog.CloseFailed(logger, exception);
        }
    }

    private async Task StartConsumerAsync(
        ActiveConsumer active,
        EventSubscription subscription,
        TaskCompletionSource ended,
        CancellationToken stoppingToken)
    {
        var channel = active.Channel;
        await channel.BasicQosAsync(prefetchSize: 0, Prefetch, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            await active.Busy.WaitAsync(CancellationToken.None);
            try
            {
                // Already delivered to this process, but the channel is about to close.
                if (stoppingToken.IsCancellationRequested || ended.Task.IsCompleted)
                {
                    return;
                }

                await HandleDeliveryAsync(subscription, delivery, stoppingToken);

                // Not cancelled by a stop: the work is done, and without the ack it would be repeated.
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
            }
            catch (Exception exception)
            {
                // Stopping, or the broker did not take the failed message. Without the ack, it stays in the queue.
                ended.TrySetException(exception);
            }
            finally
            {
                active.Busy.Release();
            }
        };

        // The broker cancels the consumer when its queue is deleted, without closing the channel.
        consumer.UnregisteredAsync += (_, _) =>
        {
            ended.TrySetException(new InvalidOperationException($"RabbitMQ cancelled the consumer of '{subscription.Queue}'."));
            return Task.CompletedTask;
        };

        await channel.BasicConsumeAsync(subscription.Queue, autoAck: false, consumer, stoppingToken);
    }

    /// <summary>Returns when the message is settled: handled, waiting for a retry, or in the dead-letter queue.</summary>
    private async Task HandleDeliveryAsync(
        EventSubscription subscription,
        BasicDeliverEventArgs delivery,
        CancellationToken stoppingToken)
    {
        var properties = delivery.BasicProperties;
        var tenantId = TenantHeader.TryRead(properties);
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = properties.CorrelationId,
            ["EventId"] = properties.MessageId,
            ["TenantId"] = tenantId,
            ["Queue"] = subscription.Queue,
        });

        try
        {
            // Never guessed, and a retry would not help.
            var tenant = tenantId ?? throw new UnreadableEventException($"The message has no valid company in the '{TenantHeader.Name}' header.");
            await subscription.DispatchAsync(services, delivery.Body, tenant, properties.CorrelationId, stoppingToken);
            ConsumerLog.Consumed(logger, subscription.EventType, subscription.Queue);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            var retries = GetRetries(properties);
            var delay = exception is UnreadableEventException ? null : options.NextRetryDelay(retries);

            if (delay is { } wait)
            {
                ConsumerLog.Retrying(logger, subscription.EventType, subscription.Queue, wait.TotalSeconds, exception);
                await MoveAsync(RabbitMqTopology.RetryQueue(subscription.Queue, wait), delivery, retries + 1, exception);
            }
            else
            {
                // The count starts over: a message moved back by hand gets every attempt again.
                ConsumerLog.DeadLettered(logger, subscription.EventType, subscription.Queue, retries + 1, exception);
                await MoveAsync(RabbitMqTopology.DeadLetterQueue(subscription.Queue), delivery, retries: 0, exception);
            }
        }
    }

    /// <summary>
    /// Copies the message to another queue. The original is acknowledged only after the broker confirms the
    /// copy, so a crash in between repeats the message instead of losing it. A stop does not interrupt it,
    /// and the sender has its own time limit.
    /// </summary>
    private Task MoveAsync(string queue, BasicDeliverEventArgs delivery, int retries, Exception exception)
    {
        // Only the type of the error: the message may carry personal data, and the log has the rest.
        var headers = new Dictionary<string, object?>
        {
            [RetriesHeader] = retries,
            [ErrorHeader] = exception.GetType().Name,
        };

        // Without it, the copy would belong to nobody.
        if (delivery.BasicProperties.Headers?.TryGetValue(TenantHeader.Name, out var tenant) is true)
        {
            headers[TenantHeader.Name] = tenant;
        }

        var properties = new BasicProperties(delivery.BasicProperties)
        {
            DeliveryMode = DeliveryModes.Persistent,
            Headers = headers,
        };

        return sender.SendAsync(string.Empty, queue, mandatory: true, properties, delivery.Body, CancellationToken.None);
    }

    private static int GetRetries(IReadOnlyBasicProperties properties) =>
        properties.Headers is { } headers && headers.TryGetValue(RetriesHeader, out var value) && value is int retries
            ? retries
            : 0;

    /// <summary>A channel, and the turn of the message it is handling.</summary>
    private sealed record ActiveConsumer(IChannel Channel)
    {
        public SemaphoreSlim Busy { get; } = new(1, 1);
    }
}

internal static partial class ConsumerLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to RabbitMQ with {ConsumerCount} consumer(s)")]
    public static partial void Consuming(ILogger logger, int consumerCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RabbitMQ consumers are not running. Starting again in {DelaySeconds} s")]
    public static partial void Stopped(ILogger logger, double delaySeconds, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A RabbitMQ channel did not close cleanly")]
    public static partial void CloseFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Consumed {EventType} from {Queue}")]
    public static partial void Consumed(ILogger logger, string eventType, string queue);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{EventType} failed in {Queue}. Trying again in {DelaySeconds} s")]
    public static partial void Retrying(ILogger logger, string eventType, string queue, double delaySeconds, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "{EventType} moved to the dead-letter queue of {Queue} after {Attempts} attempt(s)")]
    public static partial void DeadLettered(ILogger logger, string eventType, string queue, int attempts, Exception exception);
}
