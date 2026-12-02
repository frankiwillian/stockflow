using StockFlow.Application.Common.Events;

namespace StockFlow.Application.Replenishment;

/// <summary>It is time to buy a product, with the numbers of that moment.</summary>
/// <param name="EventId">Unique per event.</param>
/// <param name="OccurredAt">When it was found out.</param>
/// <param name="ProductId">Product.</param>
/// <param name="Available">Available balance that reached the reorder point.</param>
/// <param name="ReorderPoint">Reorder point of the product.</param>
/// <param name="EconomicOrderQuantity">How much to buy, always greater than zero.</param>
public sealed record StockBelowReorderPoint(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid ProductId,
    int Available,
    int ReorderPoint,
    int EconomicOrderQuantity) : IIntegrationEvent
{
    public static string EventType => "stock.below-reorder-point";
}
