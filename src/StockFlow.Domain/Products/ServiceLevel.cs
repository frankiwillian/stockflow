using StockFlow.Domain.Common;

namespace StockFlow.Domain.Products;

/// <summary>
/// Probability of not running out of stock during the lead time, with its z factor
/// for the safety stock formula (docs/produto/visao.md). Only the documented levels are allowed.
/// </summary>
public sealed record ServiceLevel
{
    private static readonly ServiceLevel[] Supported =
    [
        new(90m, 1.28m),
        new(95m, 1.65m),
        new(97.5m, 1.96m),
        new(99m, 2.33m),
    ];

    private ServiceLevel(decimal percentage, decimal z)
    {
        Percentage = percentage;
        Z = z;
    }

    // Computed on access so it does not depend on the declaration order of static initializers.
    public static ServiceLevel Default => FromPercentage(95m);

    public decimal Percentage { get; }

    public decimal Z { get; }

    public static ServiceLevel FromPercentage(decimal percentage) =>
        Array.Find(Supported, level => level.Percentage == percentage)
        ?? throw new DomainException(
            "product.invalid_service_level",
            "Service level must be 90%, 95%, 97.5% or 99%.");
}
