namespace StockFlow.Domain.Replenishment;

/// <summary>Where the demand used in the replenishment calculations came from.</summary>
public enum DemandSource
{
    /// <summary>Too little sales history and no manual demand: there is nothing to calculate from.</summary>
    None = 0,

    /// <summary>Sales of the last <see cref="DailyDemand.WindowDays"/> days.</summary>
    SalesHistory = 1,

    /// <summary>The demand typed in the product, used while it has little sales history.</summary>
    Manual = 2,
}
