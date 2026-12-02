using StockFlow.Domain.Products;

namespace StockFlow.Application.Products;

/// <summary>Helpers shared by the product use cases.</summary>
internal static class ProductRules
{
    public const string ServiceLevelMessage = "'Service Level' must be 90, 95, 97.5 or 99.";

    private static readonly decimal[] SupportedServiceLevels = [90m, 95m, 97.5m, 99m];

    public static bool BeSupportedServiceLevel(decimal? serviceLevel) =>
        serviceLevel is not { } value || SupportedServiceLevels.Contains(value);

    public static ServiceLevel ToServiceLevel(decimal? percentage) =>
        percentage is { } value ? ServiceLevel.FromPercentage(value) : ServiceLevel.Default;
}
