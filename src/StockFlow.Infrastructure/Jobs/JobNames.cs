namespace StockFlow.Infrastructure.Jobs;

public static class JobNames
{
    /// <summary>Id of the recurring job in the dashboard. Renaming it leaves the old one behind, still running.</summary>
    public const string NightlyRecalculation = "nightly-recalculation";

    /// <summary>05:00 UTC, 2 in the morning in Brasília.</summary>
    internal const string NightlyRecalculationCron = "0 5 * * *";
}
