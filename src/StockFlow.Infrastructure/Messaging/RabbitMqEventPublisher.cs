using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

internal sealed class RabbitMqEventPublisher(
    RabbitMqSender sender,
    IEnumerable<EventSubscription> subscriptions,
    ILogger<RabbitMqEventPublisher> logger)
{
    /// <summary>Returns only after the broker confirms the event, and throws otherwise.</summary>
    public async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            MessageId = message.EventId.ToString(),
            Type = message.EventType,
            Timestamp = new AmqpTimestamp(message.OccurredAt.ToUnixTimeSeconds()),
            CorrelationId = message.CorrelationId,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Headers = new Dictionary<string, object?> { [TenantHeader.Name] = TenantHeader.Format(message.TenantId) },
        };

        // With a consumer registered here, at least one queue must receive the event: the broker also confirms what it
        // discards. Without one, an event that nobody listens to is normal in publish/subscribe.
        var mandatory = subscriptions.Any(subscription => subscription.EventType == message.EventType);

        await sender.SendAsync(
            RabbitMqTopology.EventsExchange,
            message.EventType,
            mandatory,
            properties,
            Encoding.UTF8.GetBytes(message.Payload),
            cancellationToken);

        OutboxLog.Published(logger, message.EventType, message.EventId, message.CorrelationId);
    }
}
