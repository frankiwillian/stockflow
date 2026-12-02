using StockFlow.Application.Common.Events;

namespace StockFlow.UnitTests.Application;

/// <summary>Keeps the events a use case adds.</summary>
internal sealed class RecordingOutbox : IEventOutbox
{
    public List<object> Events { get; } = [];

    public void Add<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent => Events.Add(integrationEvent);
}
