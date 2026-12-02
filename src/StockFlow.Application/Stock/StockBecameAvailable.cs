using StockFlow.Application.Common.Events;

namespace StockFlow.Application.Stock;

/// <summary>The available balance of some products went up: goods arrived, or a reservation was given back.</summary>
public sealed record StockBecameAvailable(Guid EventId, DateTimeOffset OccurredAt, IReadOnlyList<Guid> ProductIds) : IIntegrationEvent
{
    public static string EventType => "stock.became-available";
}
