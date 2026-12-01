using System.Text.RegularExpressions;
using StockFlow.Domain.Common;

namespace StockFlow.Domain.Products;

/// <summary>
/// Stock keeping unit: 3 to 20 characters, A-Z, digits and single hyphens between them.
/// Input is trimmed and upper-cased. Uniqueness is enforced by persistence, not here.
/// </summary>
public sealed partial record Sku
{
    public const int MinLength = 3;
    public const int MaxLength = 20;

    private Sku(string value) => Value = value;

    public string Value { get; }

    public static Sku Create(string? value)
    {
        var normalized = value?.Trim().ToUpperInvariant() ?? string.Empty;

        if (normalized.Length is < MinLength or > MaxLength || !Format().IsMatch(normalized))
        {
            throw new DomainException(
                "product.invalid_sku",
                $"SKU must have {MinLength} to {MaxLength} characters, using only A-Z, digits and single hyphens between them.");
        }

        return new Sku(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^[A-Z0-9]+(-[A-Z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Format();
}
