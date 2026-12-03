using StockFlow.Domain.Abc;
using StockFlow.Domain.Common;

namespace StockFlow.Domain.Replenishment;

/// <summary>
/// The numbers of one product as of the last nightly recalculation. There is one per product, replaced every night.
/// The replenishment list and the ABC report calculate theirs on the spot, so these can be up to a day behind.
/// </summary>
public sealed class ProductIndicators
{
    private ProductIndicators(Guid productId) => ProductId = productId;

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private ProductIndicators()
    {
    }

    public Guid ProductId { get; }

    public decimal AverageDailyDemand { get; private set; }

    public decimal DemandStandardDeviation { get; private set; }

    public DemandSource DemandSource { get; private set; }

    public int SafetyStock { get; private set; }

    public int ReorderPoint { get; private set; }

    public int EconomicOrderQuantity { get; private set; }

    public AbcClass AbcClass { get; private set; }

    public DateTimeOffset CalculatedAt { get; private set; }

    public static ProductIndicators Create(
        Guid productId,
        DailyDemand demand,
        ReplenishmentLevels levels,
        AbcClass abcClass,
        DateTimeOffset calculatedAt)
    {
        if (productId == Guid.Empty)
        {
            throw new DomainException("product_indicators.invalid_product", "Product is required.");
        }

        var indicators = new ProductIndicators(productId);
        indicators.Update(demand, levels, abcClass, calculatedAt);
        return indicators;
    }

    public void Update(DailyDemand demand, ReplenishmentLevels levels, AbcClass abcClass, DateTimeOffset calculatedAt)
    {
        ArgumentNullException.ThrowIfNull(demand);
        ArgumentNullException.ThrowIfNull(levels);

        AverageDailyDemand = demand.Average;
        DemandStandardDeviation = demand.StandardDeviation;
        DemandSource = demand.Source;
        SafetyStock = levels.SafetyStock;
        ReorderPoint = levels.ReorderPoint;
        EconomicOrderQuantity = levels.EconomicOrderQuantity;
        AbcClass = abcClass;
        CalculatedAt = calculatedAt;
    }
}
