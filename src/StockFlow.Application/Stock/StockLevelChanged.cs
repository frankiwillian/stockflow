using StockFlow.Application.Common.Events;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Stock;

/// <summary>
/// The available balance of some products went down, or goods arrived. Not published when the balance goes up
/// for another reason (a cancelled order or a count): that never calls for a purchase.
/// </summary>
public sealed record StockLevelChanged(Guid EventId, DateTimeOffset OccurredAt, IReadOnlyList<StockLevelChange> Changes) : IIntegrationEvent
{
    public static string EventType => "stock.level-changed";
}

/// <param name="ProductId">Product.</param>
/// <param name="AvailableBefore">Available balance before the use case.</param>
/// <param name="AvailableAfter">Available balance after it.</param>
public sealed record StockLevelChange(Guid ProductId, int AvailableBefore, int AvailableAfter);

/// <summary>The available balances before a use case reserves stock, to publish what it changed.</summary>
internal sealed class StockLevels(IReadOnlyCollection<StockItem> items)
{
    private readonly List<(StockItem Item, int Before)> _levels = [.. items.Select(item => (item, item.Available))];

    /// <summary>Adds one event with the products that changed, or none when nothing did.</summary>
    public void PublishChanges(IEventOutbox outbox, DateTimeOffset now)
    {
        var changes = _levels
            .Where(level => level.Item.Available != level.Before)
            .Select(level => new StockLevelChange(level.Item.ProductId, level.Before, level.Item.Available))
            .ToList();

        if (changes.Count > 0)
        {
            outbox.Add(new StockLevelChanged(Guid.CreateVersion7(), now, changes));
        }
    }
}
