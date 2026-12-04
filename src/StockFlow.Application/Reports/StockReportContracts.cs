namespace StockFlow.Application.Reports;

public sealed record StockReportResponse
{
    /// <summary>On-hand balance × current unit cost, summed over every product. Reserved units count.</summary>
    /// <example>125000.00</example>
    public decimal StockValue { get; init; }

    /// <summary>Products registered, with or without stock.</summary>
    /// <example>120</example>
    public int ProductCount { get; init; }

    /// <summary>Products with nothing available.</summary>
    /// <example>3</example>
    public int StockoutCount { get; init; }

    /// <summary>Products with something available, at or below the reorder point.</summary>
    /// <example>8</example>
    public int AttentionCount { get; init; }
}
