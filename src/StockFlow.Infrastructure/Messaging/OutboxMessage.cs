using System.Text;
using StockFlow.Application.Common.Events;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>An event saved with the change that caused it, waiting to be published (ADR 0007).</summary>
public sealed class OutboxMessage
{
    public const int EventTypeMaxLength = 200;

    // The limit of an AMQP short string, so any id received in a message fits.
    public const int CorrelationIdMaxLength = 255;

    // Used by EF Core and by From.
    private OutboxMessage()
    {
        EventType = null!;
        Payload = null!;
    }

    /// <summary>Given by the database. Publishing follows this order.</summary>
    public long Id { get; private set; }

    public Guid EventId { get; private init; }

    /// <summary>The company where it happened. It goes to the broker with the event, so the consumers work for the same one.</summary>
    public Guid TenantId { get; private init; }

    public string EventType { get; private init; }

    /// <summary>The event in JSON, exactly as it goes to the broker.</summary>
    public string Payload { get; private init; }

    public DateTimeOffset OccurredAt { get; private init; }

    public string? CorrelationId { get; private init; }

    /// <summary>When the broker confirmed the event. Null while it is pending.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    public static OutboxMessage From<TEvent>(TEvent integrationEvent, Guid tenantId, string? correlationId)
        where TEvent : IIntegrationEvent => new()
        {
            EventId = integrationEvent.EventId,
            TenantId = tenantId,
            EventType = TEvent.EventType,
            Payload = Encoding.UTF8.GetString(EventSerializer.Serialize(integrationEvent)),
            OccurredAt = integrationEvent.OccurredAt,
            CorrelationId = correlationId,
        };

    public void MarkAsPublished(DateTimeOffset publishedAt) => PublishedAt = publishedAt;
}
