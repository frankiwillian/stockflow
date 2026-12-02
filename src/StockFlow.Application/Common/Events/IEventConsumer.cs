namespace StockFlow.Application.Common.Events;

/// <summary>
/// Reacts to one type of event. Throwing means "try again later". The consumer only changes entities: when it
/// returns, its changes are saved together with the record that this event was handled, so a repeated event has
/// no effect (ADR 0008). Calling <see cref="IUnitOfWork.SaveChangesAsync"/> inside would break that.
/// </summary>
public interface IEventConsumer<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task ConsumeAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
