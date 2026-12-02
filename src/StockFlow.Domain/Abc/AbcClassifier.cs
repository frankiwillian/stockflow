namespace StockFlow.Domain.Abc;

/// <summary>Builds the ABC curve (docs/produto/visao.md). Pure function: no state, clock or storage.</summary>
public static class AbcClassifier
{
    /// <summary>Class A goes up to this part of the total consumption value.</summary>
    public const decimal ClassALimit = 0.80m;

    /// <summary>Class B goes from <see cref="ClassALimit"/> up to this part of the total. The rest is class C.</summary>
    public const decimal ClassBLimit = 0.95m;

    /// <summary>
    /// Orders the products by consumption value, highest first, and classifies each one by the value accumulated
    /// before it. The product that crosses a line stays in the higher class: otherwise a product that makes up all
    /// the sales would accumulate 100% and be C.
    /// </summary>
    /// <param name="consumption">Every product, including the ones without sales: the percentages depend on the total.</param>
    public static IReadOnlyList<AbcClassification> Classify(IReadOnlyCollection<ProductConsumption> consumption)
    {
        ArgumentNullException.ThrowIfNull(consumption);

        var total = consumption.Sum(product => product.Value);
        var curve = new List<AbcClassification>(consumption.Count);
        var accumulated = 0m;

        foreach (var product in consumption
            .OrderByDescending(product => product.Value)
            .ThenBy(product => product.Sku.Value, StringComparer.Ordinal))
        {
            var abcClass = ClassOf(accumulated, total);
            accumulated += product.Value;

            curve.Add(new AbcClassification(
                product,
                PercentageOf(product.Value, total),
                PercentageOf(accumulated, total),
                abcClass));
        }

        return curve;
    }

    // Compares values instead of percentages, so the lines do not depend on the rounding of a division.
    // Products without sales come last, when everything is already accumulated, so they are always C.
    private static AbcClass ClassOf(decimal accumulatedBefore, decimal total) =>
        accumulatedBefore < total * ClassALimit ? AbcClass.A
        : accumulatedBefore < total * ClassBLimit ? AbcClass.B
        : AbcClass.C;

    private static decimal PercentageOf(decimal value, decimal total) => total == 0 ? 0 : value / total * 100;
}
