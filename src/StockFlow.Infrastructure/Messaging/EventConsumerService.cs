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
    RabbitMqConnection connection,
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
                ConsumerLog.Disconnected(logger, options.ReconnectDelay.TotalSeconds, exception);
            }

            await Task.Delay(options.ReconnectDelay, stoppingToken);
        }
    }

    private async Task ConsumeUntilDisconnectedAsync(CancellationToken stoppingToken)
    {
        var current = await connection.GetAsync(stoppingToken);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        current.ConnectionShutdownAsync += OnShutdownAsync;

        var channels = new List<IChannel>();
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
                channels.Add(channel);
                channel.ChannelShutdownAsync += OnShutdownAsync;
                await StartConsumerAsync(channel, subscription, disconnected, stoppingToken);
            }

            // The connection may have dropped before the event above was attached.
            if (!current.IsOpen)
            {
                throw new InvalidOperationException("The connection to RabbitMQ was lost during startup.");
            }

            ConsumerLog.Consuming(logger, _subscriptions.Count);
            await disconnected.Task.WaitAsync(stoppingToken);
        }
        finally
        {
            current.ConnectionShutdownAsync -= OnShutdownAsync;

            // Closing a channel returns its unacknowledged messages to the queue.
            foreach (var channel in channels)
            {
                channel.ChannelShutdownAsync -= OnShutdownAsync;
                await channel.DisposeAsync();
            }
        }

        Task OnShutdownAsync(object sender, ShutdownEventArgs args)
        {
            disconnected.TrySetException(new InvalidOperationException($"RabbitMQ closed the connection: {args.ReplyText}"));
            return Task.CompletedTask;
        }
    }

    private async Task StartConsumerAsync(
        IChannel channel,
        EventSubscription subscription,
        TaskCompletionSource disconnected,
        CancellationToken stoppingToken)
    {
        await channel.BasicQosAsync(prefetchSize: 0, Prefetch, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await HandleDeliveryAsync(subscription, delivery, stoppingToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, stoppingToken);
            }
            catch (Exception exception)
            {
                // Stopping, or the broker did not take the failed message. Without the ack, it stays in the queue.
                disconnected.TrySetException(exception);
            }
        };

        // The broker cancels the consumer when its queue is deleted, without closing the channel.
        consumer.UnregisteredAsync += (_, _) =>
        {
            disconnected.TrySetException(new InvalidOperationException($"RabbitMQ cancelled the consumer of '{subscription.Queue}'."));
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
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = properties.CorrelationId,
            ["EventId"] = properties.MessageId,
            ["Queue"] = subscription.Queue,
        });

        try
        {
            await subscription.DispatchAsync(services, delivery.Body, stoppingToken);
            ConsumerLog.Consumed(logger, subscription.EventType, subscription.Queue);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            var retries = GetRetries(properties);
            var delay = exception is UnreadableEventException ? null : options.NextRetryDelay(retries);

            if (delay is { } wait)
            {
                ConsumerLog.Retrying(logger, subscription.EventType, subscription.Queue, wait.TotalSeconds, exception);
                await MoveAsync(RabbitMqTopology.RetryQueue(subscription.Queue, wait), delivery, retries + 1, exception, stoppingToken);
            }
            else
            {
                ConsumerLog.DeadLettered(logger, subscription.EventType, subscription.Queue, retries + 1, exception);
                await MoveAsync(RabbitMqTopology.DeadLetterQueue(subscription.Queue), delivery, retries, exception, stoppingToken);
            }
        }
    }

    /// <summary>
    /// Copies the message to another queue. The original is acknowledged only after the broker confirms the
    /// copy, so a crash in between repeats the message instead of losing it.
    /// </summary>
    private Task MoveAsync(
        string queue,
        BasicDeliverEventArgs delivery,
        int retries,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties(delivery.BasicProperties)
        {
            DeliveryMode = DeliveryModes.Persistent,

            // Only the type of the error: the message may carry personal data, and the log has the rest.
            Headers = new Dictionary<string, object?>
            {
                [RetriesHeader] = retries,
                [ErrorHeader] = exception.GetType().Name,
            },
        };

        return sender.SendAsync(string.Empty, queue, mandatory: true, properties, delivery.Body, cancellationToken);
    }

    private static int GetRetries(IReadOnlyBasicProperties properties) =>
        properties.Headers is { } headers && headers.TryGetValue(RetriesHeader, out var value) && value is int retries
            ? retries
            : 0;
}

internal static partial class ConsumerLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to RabbitMQ with {ConsumerCount} consumer(s)")]
    public static partial void Consuming(ILogger logger, int consumerCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Not connected to RabbitMQ. Trying again in {DelaySeconds} s")]
    public static partial void Disconnected(ILogger logger, double delaySeconds, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Consumed {EventType} from {Queue}")]
    public static partial void Consumed(ILogger logger, string eventType, string queue);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{EventType} failed in {Queue}. Trying again in {DelaySeconds} s")]
    public static partial void Retrying(ILogger logger, string eventType, string queue, double delaySeconds, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "{EventType} moved to the dead-letter queue of {Queue} after {Attempts} attempt(s)")]
    public static partial void DeadLettered(ILogger logger, string eventType, string queue, int attempts, Exception exception);
}
