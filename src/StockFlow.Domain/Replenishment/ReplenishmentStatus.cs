namespace StockFlow.Domain.Replenishment;

/// <summary>How urgent it is to buy a product (docs/produto/visao.md), from the most to the least urgent.</summary>
public enum ReplenishmentStatus
{
    /// <summary>Nothing available, even when there is no demand: the product may not sell because it is out of stock.</summary>
    Stockout = 1,

    /// <summary>Available at or below the reorder point: time to buy.</summary>
    Attention = 2,

    /// <summary>Available above the reorder point.</summary>
    Ok = 3,
}
