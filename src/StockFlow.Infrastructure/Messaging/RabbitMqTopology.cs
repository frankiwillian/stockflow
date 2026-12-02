using System.Globalization;
using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>Exchange and queues, and their names (ADR 0006). Declaring what already exists does nothing.</summary>
internal static class RabbitMqTopology
{
    /// <summary>Topic exchange that receives every event. The routing key is the event type.</summary>
    public const string EventsExchange = "stockflow.events";

    /// <summary>Messages that failed every attempt, or that could not be read, wait here for a person.</summary>
    public static string DeadLetterQueue(string queue) => $"{queue}.dead";

    /// <summary>
    /// Holding queue of one delay. The delay is in the name because a queue cannot change its TTL:
    /// new delays get new queues instead of a declaration error.
    /// </summary>
    public static string RetryQueue(string queue, TimeSpan delay) => delay.TotalMilliseconds % 1000 == 0
        ? string.Create(CultureInfo.InvariantCulture, $"{queue}.retry.{delay.TotalSeconds:0}s")
        : string.Create(CultureInfo.InvariantCulture, $"{queue}.retry.{delay.TotalMilliseconds:0}ms");

    public static Task DeclareExchangeAsync(IChannel channel, CancellationToken cancellationToken) =>
        channel.ExchangeDeclareAsync(EventsExchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);

    /// <summary>Declares the consumer queue bound to its event, the dead-letter queue and one holding queue per delay.</summary>
    public static async Task DeclareQueuesAsync(
        IChannel channel,
        EventSubscription subscription,
        IEnumerable<TimeSpan> retryDelays,
        CancellationToken cancellationToken)
    {
        var queue = subscription.Queue;

        // The holding and dead-letter queues come first: a message must never fail without a place to go.
        await DeclareQueueAsync(channel, DeadLetterQueue(queue), arguments: null, cancellationToken);
        foreach (var delay in retryDelays)
        {
            // Nobody consumes a holding queue. When the TTL ends, the broker moves the message back.
            var arguments = new Dictionary<string, object?>
            {
                ["x-message-ttl"] = (long)delay.TotalMilliseconds,
                ["x-dead-letter-exchange"] = string.Empty,
                ["x-dead-letter-routing-key"] = queue,
            };
            await DeclareQueueAsync(channel, RetryQueue(queue, delay), arguments, cancellationToken);
        }

        await DeclareQueueAsync(channel, queue, arguments: null, cancellationToken);
        await channel.QueueBindAsync(queue, EventsExchange, subscription.EventType, cancellationToken: cancellationToken);
    }

    private static Task<QueueDeclareOk> DeclareQueueAsync(
        IChannel channel,
        string queue,
        Dictionary<string, object?>? arguments,
        CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false, arguments, cancellationToken: cancellationToken);
}
