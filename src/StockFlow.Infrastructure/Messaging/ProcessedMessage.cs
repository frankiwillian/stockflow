namespace StockFlow.Infrastructure.Messaging;

/// <summary>
/// An event that a consumer already handled, saved with what the consumer changed (ADR 0008). The key stops
/// a repeated event from taking effect twice.
/// </summary>
public sealed class ProcessedMessage(string consumer, Guid eventId, DateTimeOffset processedAt)
{
    // The limit of an AMQP queue name.
    public const int ConsumerMaxLength = 255;

    /// <summary>The consumer's queue. Each consumer of the same event handles it once.</summary>
    public string Consumer { get; private init; } = consumer;

    public Guid EventId { get; private init; } = eventId;

    public DateTimeOffset ProcessedAt { get; private init; } = processedAt;
}
