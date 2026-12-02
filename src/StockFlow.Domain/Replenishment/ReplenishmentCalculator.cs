using StockFlow.Domain.Products;

namespace StockFlow.Domain.Replenishment;

/// <summary>
/// Formulas that say when and how much to buy (docs/produto/visao.md). Pure functions: no state, clock or storage.
/// Results are whole units, rounded up, and stop at <see cref="int.MaxValue"/>, the largest balance a stock item can
/// have, so one product with absurd values does not break the calculation of all the others.
/// </summary>
public static class ReplenishmentCalculator
{
    private const int DaysPerYear = 365;

    /// <summary>
    /// Decimal places kept before rounding up. Divisions and square roots leave a residue in the last places, and
    /// without this 2.000…01 would become 3.
    /// </summary>
    private const int SignificantDecimalPlaces = 6;

    public static ReplenishmentLevels Calculate(Product product, DailyDemand demand, ReplenishmentParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(demand);

        var safetyStock = SafetyStock(product.ServiceLevel, demand.StandardDeviation, product.LeadTimeDays);

        return new ReplenishmentLevels(
            safetyStock,
            ReorderPoint(demand.Average, product.LeadTimeDays, safetyStock),
            EconomicOrderQuantity(demand.Average, product.UnitCost, product.PackMultiple, parameters));
    }

    /// <summary>ES = z × σd × √L.</summary>
    public static int SafetyStock(ServiceLevel serviceLevel, decimal demandDeviation, int leadTimeDays)
    {
        ArgumentNullException.ThrowIfNull(serviceLevel);
        ArgumentOutOfRangeException.ThrowIfNegative(demandDeviation);
        ArgumentOutOfRangeException.ThrowIfLessThan(leadTimeDays, 1);

        return RoundUp(serviceLevel.Z * demandDeviation * (decimal)Math.Sqrt(leadTimeDays));
    }

    /// <summary>PP = d̄ × L + ES. It takes the rounded safety stock, so the numbers people see add up.</summary>
    public static int ReorderPoint(decimal averageDailyDemand, int leadTimeDays, int safetyStock)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(averageDailyDemand);
        ArgumentOutOfRangeException.ThrowIfLessThan(leadTimeDays, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(safetyStock);

        return RoundUp((averageDailyDemand * leadTimeDays) + safetyStock);
    }

    /// <summary>
    /// EOQ = √((2 × D × S) / H), where D is the demand of a year and H = unit cost × annual holding rate,
    /// rounded up to a multiple of the pack. Without demand there is nothing to buy, so it is zero.
    /// </summary>
    public static int EconomicOrderQuantity(
        decimal averageDailyDemand,
        decimal unitCost,
        int packMultiple,
        ReplenishmentParameters parameters)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(averageDailyDemand);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(unitCost);
        ArgumentOutOfRangeException.ThrowIfLessThan(packMultiple, 1);
        ArgumentNullException.ThrowIfNull(parameters);

        // double: the product under the root can go over the decimal range.
        var annualDemand = (double)averageDailyDemand * DaysPerYear;
        var holdingCost = (double)unitCost * (double)parameters.AnnualHoldingRate;
        var quantity = Math.Sqrt(2 * annualDemand * (double)parameters.OrderCost / holdingCost);

        var units = RoundUp((decimal)Math.Min(quantity, int.MaxValue));
        var packs = Math.Min(((long)units + packMultiple - 1) / packMultiple, int.MaxValue / packMultiple);
        return (int)packs * packMultiple;
    }

    private static int RoundUp(decimal value) =>
        (int)Math.Min(decimal.Ceiling(decimal.Round(value, SignificantDecimalPlaces)), int.MaxValue);
}
