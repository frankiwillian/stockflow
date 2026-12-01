using System.Diagnostics.CodeAnalysis;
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

    public const string FormatDescription =
        "SKU must have 3 to 20 characters, using only A-Z, digits and single hyphens between them.";

    public static Sku Create(string? value) =>
        TryCreate(value, out var sku) ? sku : throw new DomainException("product.invalid_sku", FormatDescription);

    public static bool TryCreate(string? value, [NotNullWhen(true)] out Sku? sku)
    {
        var trimmed = value?.Trim() ?? string.Empty;

        // Validate before upper-casing: some non-ASCII letters (such as 'ı') upper-case to A-Z.
        if (trimmed.Length is < MinLength or > MaxLength || !Format().IsMatch(trimmed))
        {
            sku = null;
            return false;
        }

        sku = new Sku(trimmed.ToUpperInvariant());
        return true;
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^[A-Za-z0-9]+(-[A-Za-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Format();
}
