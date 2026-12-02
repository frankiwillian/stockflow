namespace StockFlow.Domain.Replenishment;

/// <summary>
/// Average (d̄) and standard deviation (σd) of the daily demand of one product, the input of the
/// replenishment formulas (docs/produto/visao.md).
/// </summary>
public sealed record DailyDemand
{
    /// <summary>Days of sales that count, ending yesterday: today is left out because it is not over yet.</summary>
    public const int WindowDays = 90;

    /// <summary>With fewer days than this since the first sale, the manual demand is used instead.</summary>
    public const int MinHistoryDays = 30;

    private DailyDemand(decimal average, decimal standardDeviation, DemandSource source)
    {
        Average = average;
        StandardDeviation = standardDeviation;
        Source = source;
    }

    public decimal Average { get; }

    public decimal StandardDeviation { get; }

    public DemandSource Source { get; }

    /// <summary>Estimates the demand from the sales history or, while it is too short, from the manual demand.</summary>
    /// <param name="sales">Sales of the window, in any order. Days without sales can be left out: they count as zero.</param>
    /// <param name="firstSaleOn">Day of the first sale ever, even if it is older than the window. Null if it never sold.</param>
    /// <param name="today">Reference date.</param>
    /// <param name="manualDailyDemand">Demand typed in the product, if any. It has no deviation.</param>
    public static DailyDemand Estimate(
        IReadOnlyCollection<DailySales> sales,
        DateOnly? firstSaleOn,
        DateOnly today,
        decimal? manualDailyDemand)
    {
        ArgumentNullException.ThrowIfNull(sales);

        if (manualDailyDemand is { } manual)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(manual, nameof(manualDailyDemand));
        }

        // A wrong first sale would silently change the number of days the demand is divided by.
        if (sales.Any(sale => firstSaleOn is null || sale.Date < firstSaleOn))
        {
            throw new ArgumentException("There are sales before the date of the first sale.", nameof(firstSaleOn));
        }

        var historyDays = firstSaleOn is { } first ? Math.Min(today.DayNumber - first.DayNumber, WindowDays) : 0;

        if (historyDays >= MinHistoryDays)
        {
            return FromHistory(sales, today, historyDays);
        }

        return manualDailyDemand is { } demand
            ? new DailyDemand(demand, 0, DemandSource.Manual)
            : new DailyDemand(0, 0, DemandSource.None);
    }

    private static DailyDemand FromHistory(IReadOnlyCollection<DailySales> sales, DateOnly today, int days)
    {
        var start = today.AddDays(-days);
        var totals = sales
            .Where(sale => sale.Date >= start && sale.Date < today)
            .GroupBy(sale => sale.Date, (_, sameDay) => sameDay.Sum(sale => (decimal)sale.Quantity))
            .ToList();

        // Sample variance: (n × Σx² − (Σx)²) / (n × (n − 1)). Days without sales add zero to both sums, and
        // everything before the division is a whole number, so a constant demand gives exactly zero.
        var sum = totals.Sum();
        var sumOfSquares = totals.Sum(total => total * total);
        var variance = ((days * sumOfSquares) - (sum * sum)) / (days * (days - 1));

        return new DailyDemand(sum / days, (decimal)Math.Sqrt((double)variance), DemandSource.SalesHistory);
    }
}
