namespace StockFlow.Application.Common.Events;

public interface IEventPublisher
{
    /// <summary>
    /// Returns only after the broker confirms the event, and throws otherwise. Every consumer queue that
    /// exists at that moment gets a copy; with no queue bound to the event, nobody receives it.
    /// </summary>
    /// <param name="integrationEvent">The event to publish.</param>
    /// <param name="correlationId">Ties the consumers' logs to the request that caused the event.</param>
    /// <param name="cancellationToken">Cancels the wait. The broker may have received the event already.</param>
    Task PublishAsync<TEvent>(TEvent integrationEvent, string? correlationId, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent;
}
