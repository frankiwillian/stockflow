using StockFlow.Application.Common;
using StockFlow.Domain.Abc;

namespace StockFlow.Application.Reports;

public sealed record AbcReportResponse
{
    /// <summary>First day of the period, in Brasília.</summary>
    /// <example>2025-12-03</example>
    public DateOnly From { get; init; }

    /// <summary>Last day of the period: today in Brasília.</summary>
    /// <example>2026-12-02</example>
    public DateOnly To { get; init; }

    /// <summary>Consumption value of all products in the period.</summary>
    /// <example>50000.00</example>
    public decimal ConsumptionValue { get; init; }

    /// <summary>Totals of classes A, B and C, in this order. They cover every product, not only the page.</summary>
    public required IReadOnlyList<AbcClassSummary> Classes { get; init; }

    /// <summary>One page of the curve, from the highest to the lowest consumption value.</summary>
    public required PagedResult<AbcProductResponse> Products { get; init; }
}

public sealed record AbcClassSummary
{
    /// <example>A</example>
    public AbcClass Class { get; init; }

    /// <example>12</example>
    public int ProductCount { get; init; }

    /// <example>40500.00</example>
    public decimal ConsumptionValue { get; init; }

    /// <summary>Part of the total consumption value, from 0 to 100.</summary>
    /// <example>81</example>
    public decimal Percentage { get; init; }
}

public sealed record AbcProductResponse
{
    /// <example>0193a8f2-6c1e-7a4b-9d3e-2f6b8c0a1e57</example>
    public Guid ProductId { get; init; }

    /// <example>PAR-M8-50</example>
    public required string Sku { get; init; }

    /// <example>Parafuso sextavado M8 x 50 mm</example>
    public required string Name { get; init; }

    /// <summary>Units shipped in sales orders in the period.</summary>
    /// <example>8000</example>
    public long QuantitySold { get; init; }

    /// <summary>Current unit cost of the product.</summary>
    /// <example>1.25</example>
    public decimal UnitCost { get; init; }

    /// <summary>Quantity sold × unit cost.</summary>
    /// <example>10000.00</example>
    public decimal ConsumptionValue { get; init; }

    /// <summary>Part of the total consumption value, from 0 to 100.</summary>
    /// <example>20</example>
    public decimal Percentage { get; init; }

    /// <summary>Percentage accumulated from the first product of the curve to this one.</summary>
    /// <example>20</example>
    public decimal CumulativePercentage { get; init; }

    /// <summary>A, B or C, by the percentage accumulated before the product.</summary>
    /// <example>A</example>
    public AbcClass Class { get; init; }
}
