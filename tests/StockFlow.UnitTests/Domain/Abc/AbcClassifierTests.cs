using StockFlow.Domain.Abc;
using StockFlow.Domain.Products;

namespace StockFlow.UnitTests.Domain.Abc;

public class AbcClassifierTests
{
    private static ProductConsumption Consumption(string sku, decimal value) => new(Guid.NewGuid(), Sku.Create(sku), value);

    /// <summary>One product per value: P-001, P-002...</summary>
    private static IReadOnlyList<AbcClassification> Classify(params decimal[] values) =>
        AbcClassifier.Classify([.. values.Select((value, index) => Consumption($"P-{index + 1:D3}", value))]);

    private static string ClassesOf(IEnumerable<AbcClassification> curve) => string.Concat(curve.Select(item => item.Class));

    // The class comes from the percentage accumulated before each product: below 80 is A, below 95 is B, the rest is C.
    // Every row adds up to 10,000, so 8,000 is 80% and 9,500 is 95%.
    [Theory]
    [InlineData(new[] { 5000, 3000, 1500, 500 }, "AABC")] // before: 0, 50, 80 and 95. Exactly on the line is already the next class
    [InlineData(new[] { 5000, 2999, 1501, 500 }, "AAAC")] // before: 0, 50, 79.99 and 95. The third crosses 80 and is still A
    [InlineData(new[] { 8000, 1499, 501 }, "ABB")] // before: 0, 80 and 94.99. The third crosses 95 and is still B
    [InlineData(new[] { 9000, 800, 200 }, "ABC")] // before: 0, 90 and 98. The first crosses 80 by itself
    [InlineData(new[] { 9600, 400 }, "AC")] // before: 0 and 96. The first crosses both lines, so there is no B
    [InlineData(new[] { 6000, 4000 }, "AA")] // before: 0 and 60
    public void Classify_ShouldFollowTheCumulativeValue(int[] values, string expectedClasses)
    {
        var curve = Classify([.. values.Select(value => (decimal)value)]);

        ClassesOf(curve).ShouldBe(expectedClasses);
    }

    [Fact]
    public void Classify_SingleProduct_ShouldBeA()
    {
        var item = Classify(0.01m).ShouldHaveSingleItem();

        item.Class.ShouldBe(AbcClass.A);
        item.Percentage.ShouldBe(100m);
        item.CumulativePercentage.ShouldBe(100m);
    }

    [Fact]
    public void Classify_ShouldOrderByValueAndAccumulateThePercentages()
    {
        var small = Consumption("P-001", 50m);
        var big = Consumption("P-002", 250m);
        var medium = Consumption("P-003", 100m);

        var curve = AbcClassifier.Classify([small, big, medium]);

        // Total 400: 250 = 62.5%, 100 = 25% and 50 = 12.5%.
        curve.ShouldBe(
        [
            new AbcClassification(big, 62.5m, 62.5m, AbcClass.A),
            new AbcClassification(medium, 25m, 87.5m, AbcClass.A),
            new AbcClassification(small, 12.5m, 100m, AbcClass.B),
        ]);
    }

    [Fact]
    public void Classify_WhenTheSharesAreRepeatingDecimals_ShouldEndAtExactly100()
    {
        var curve = Classify(1m, 1m, 1m);

        curve[^1].CumulativePercentage.ShouldBe(100m);
    }

    [Fact]
    public void Classify_ProductWithoutSales_ShouldBeC()
    {
        var curve = Classify(0m, 10m, 0m);

        ClassesOf(curve).ShouldBe("ACC");
        curve[1].Percentage.ShouldBe(0m);
        curve[1].CumulativePercentage.ShouldBe(100m);
    }

    [Fact]
    public void Classify_WhenNothingWasSold_ShouldBeAllC()
    {
        var curve = Classify(0m, 0m);

        ClassesOf(curve).ShouldBe("CC");
        curve.ShouldAllBe(item => item.Percentage == 0m && item.CumulativePercentage == 0m);
    }

    [Fact]
    public void Classify_WithoutProducts_ShouldBeEmpty() => Classify().ShouldBeEmpty();

    [Fact]
    public void Classify_Ties_ShouldBeOrderedBySku()
    {
        var curve = AbcClassifier.Classify([Consumption("P-B", 10m), Consumption("P-C", 10m), Consumption("P-A", 10m)]);

        curve.Select(item => item.Consumption.Sku.Value).ShouldBe(["P-A", "P-B", "P-C"]);
    }

    [Fact]
    public void Consumption_WithNegativeValue_ShouldThrow() =>
        Should.Throw<ArgumentOutOfRangeException>(() => Consumption("P-001", -0.01m));
}
