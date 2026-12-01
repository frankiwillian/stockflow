using StockFlow.Domain.Common;
using StockFlow.Domain.Products;

namespace StockFlow.UnitTests.Domain.Products;

public class ServiceLevelTests
{
    [Theory]
    [InlineData(90, 1.28)]
    [InlineData(95, 1.65)]
    [InlineData(97.5, 1.96)]
    [InlineData(99, 2.33)]
    public void FromPercentage_WithSupportedValue_ShouldReturnZFactor(double percentage, double expectedZ)
    {
        var serviceLevel = ServiceLevel.FromPercentage((decimal)percentage);

        serviceLevel.Percentage.ShouldBe((decimal)percentage);
        serviceLevel.Z.ShouldBe((decimal)expectedZ);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(96)]
    [InlineData(100)]
    [InlineData(-95)]
    public void FromPercentage_WithUnsupportedValue_ShouldThrow(double percentage)
    {
        var exception = Should.Throw<DomainException>(() => ServiceLevel.FromPercentage((decimal)percentage));

        exception.Code.ShouldBe("product.invalid_service_level");
    }

    [Fact]
    public void Default_ShouldBe95Percent()
    {
        ServiceLevel.Default.Percentage.ShouldBe(95m);
        ServiceLevel.Default.Z.ShouldBe(1.65m);
    }

    [Fact]
    public void FromPercentage_WithSameValue_ShouldBeEqual()
    {
        ServiceLevel.FromPercentage(97.5m).ShouldBe(ServiceLevel.FromPercentage(97.50m));
    }
}
