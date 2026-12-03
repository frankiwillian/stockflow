using StockFlow.Domain.Abc;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Application.Replenishment;

public sealed record ReplenishmentResponse
{
    /// <example>0193a8f2-6c1e-7a4b-9d3e-2f6b8c0a1e57</example>
    public Guid ProductId { get; init; }

    /// <example>PAR-M8-50</example>
    public required string Sku { get; init; }

    /// <example>Parafuso sextavado M8 x 50 mm</example>
    public required string Name { get; init; }

    /// <summary>On-hand balance minus reservations.</summary>
    /// <example>95</example>
    public int Available { get; init; }

    /// <summary>Extra stock that covers demand above the average during the lead time.</summary>
    /// <example>20</example>
    public int SafetyStock { get; init; }

    /// <summary>Buy when the available balance is at or below this quantity.</summary>
    /// <example>110</example>
    public int ReorderPoint { get; init; }

    /// <summary>How much to buy, a multiple of the product's pack. Zero when there is no demand.</summary>
    /// <example>276</example>
    public int EconomicOrderQuantity { get; init; }

    /// <summary>Stockout, Attention or Ok.</summary>
    /// <example>Attention</example>
    public ReplenishmentStatus Status { get; init; }

    /// <summary>
    /// Where the demand came from. The levels are zero with None, when there is no data to calculate from,
    /// and with SalesHistory when nothing sold in the last 90 days.
    /// </summary>
    /// <example>SalesHistory</example>
    public DemandSource DemandSource { get; init; }

    /// <summary>
    /// A, B or C in the ABC curve, as of the last nightly recalculation, unlike the other numbers, which are of now.
    /// Null while the product was never in one.
    /// </summary>
    /// <example>A</example>
    public AbcClass? AbcClass { get; init; }

    /// <summary>When the ABC class was calculated. Null while there is none.</summary>
    /// <example>2026-12-02T05:00:07+00:00</example>
    public DateTimeOffset? AbcCalculatedAt { get; init; }
}
