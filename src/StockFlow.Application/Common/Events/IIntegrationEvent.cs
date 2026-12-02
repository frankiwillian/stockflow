namespace StockFlow.Application.Common.Events;

/// <summary>Something that already happened and that other parts of the system may react to.</summary>
public interface IIntegrationEvent
{
    /// <summary>
    /// Stable name on the wire, in lower case, such as <c>sales-order.created</c>. Consumers bind to it,
    /// so renaming the class is safe and changing this value is not.
    /// </summary>
    static abstract string EventType { get; }

    /// <summary>Unique per event. Delivery is at least once, so consumers use it to ignore repeats.</summary>
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}
