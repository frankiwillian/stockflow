using RabbitMQ.Client;
using StockFlow.Application.Common.Events;

namespace StockFlow.Infrastructure.Messaging;

internal sealed class RabbitMqEventPublisher(RabbitMqSender sender) : IEventPublisher
{
    public Task PublishAsync<TEvent>(TEvent integrationEvent, string? correlationId, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        var properties = new BasicProperties
        {
            MessageId = integrationEvent.EventId.ToString(),
            Type = TEvent.EventType,
            Timestamp = new AmqpTimestamp(integrationEvent.OccurredAt.ToUnixTimeSeconds()),
            CorrelationId = correlationId,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
        };

        // Not mandatory: an event that nobody listens to is normal in publish/subscribe.
        return sender.SendAsync(
            RabbitMqTopology.EventsExchange,
            TEvent.EventType,
            mandatory: false,
            properties,
            EventSerializer.Serialize(integrationEvent),
            cancellationToken);
    }
}
