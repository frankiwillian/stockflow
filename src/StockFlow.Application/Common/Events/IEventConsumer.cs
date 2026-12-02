namespace StockFlow.Application.Common.Events;

/// <summary>
/// Reacts to one type of event. Throwing means "try again later", so the consumer must be safe to run
/// more than once for the same <see cref="IIntegrationEvent.EventId"/>.
/// </summary>
public interface IEventConsumer<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task ConsumeAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
