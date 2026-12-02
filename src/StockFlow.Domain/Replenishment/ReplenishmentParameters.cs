using StockFlow.Domain.Common;

namespace StockFlow.Domain.Replenishment;

/// <summary>Costs behind the economic order quantity. They apply to every product (docs/produto/visao.md).</summary>
public sealed record ReplenishmentParameters
{
    public const decimal DefaultOrderCost = 50m;
    public const decimal DefaultAnnualHoldingRate = 0.25m;

    private ReplenishmentParameters(decimal orderCost, decimal annualHoldingRate)
    {
        OrderCost = orderCost;
        AnnualHoldingRate = annualHoldingRate;
    }

    public static ReplenishmentParameters Default => Create();

    /// <summary>Cost of placing one purchase order (S), in the system currency, whatever its size.</summary>
    public decimal OrderCost { get; }

    /// <summary>Cost of holding one unit for a year, as a fraction of its unit cost: 0.25 means 25%.</summary>
    public decimal AnnualHoldingRate { get; }

    public static ReplenishmentParameters Create(
        decimal orderCost = DefaultOrderCost,
        decimal annualHoldingRate = DefaultAnnualHoldingRate)
    {
        if (orderCost <= 0)
        {
            throw new DomainException("replenishment.invalid_order_cost", "Order cost must be greater than zero.");
        }

        // The upper limit catches a percentage typed as 25 instead of 0.25.
        if (annualHoldingRate is <= 0 or > 1)
        {
            throw new DomainException(
                "replenishment.invalid_holding_rate",
                "Annual holding rate must be a fraction greater than 0 and up to 1 (0.25 means 25%).");
        }

        return new ReplenishmentParameters(orderCost, annualHoldingRate);
    }
}
