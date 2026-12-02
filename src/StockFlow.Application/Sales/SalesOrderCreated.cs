using StockFlow.Application.Common.Events;

namespace StockFlow.Application.Sales;

/// <summary>A sales order was saved and its stock is not reserved yet.</summary>
public sealed record SalesOrderCreated(Guid EventId, DateTimeOffset OccurredAt, Guid OrderId) : IIntegrationEvent
{
    public static string EventType => "sales-order.created";
}
