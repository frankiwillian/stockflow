namespace StockFlow.Application.Common.Events;

/// <summary>The only way to publish an event from a use case (ADR 0007).</summary>
public interface IEventOutbox
{
    /// <summary>
    /// Adds the event to the current use case. It is saved by the same <see cref="IUnitOfWork.SaveChangesAsync"/>
    /// as the rest, and published later by the Worker. Without that save, nothing is published.
    /// </summary>
    void Add<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent;
}
