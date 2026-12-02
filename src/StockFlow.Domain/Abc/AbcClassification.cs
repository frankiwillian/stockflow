namespace StockFlow.Domain.Abc;

/// <summary>The place of one product in the ABC curve.</summary>
/// <param name="Consumption">The product and its consumption value.</param>
/// <param name="Percentage">Part of the total consumption value, from 0 to 100, not rounded.</param>
/// <param name="CumulativePercentage">Sum of the percentages from the first product of the curve to this one.</param>
/// <param name="Class">A, B or C.</param>
public sealed record AbcClassification(
    ProductConsumption Consumption,
    decimal Percentage,
    decimal CumulativePercentage,
    AbcClass Class);
