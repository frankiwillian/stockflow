using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Domain.Replenishment;
using StockFlow.Infrastructure;

namespace StockFlow.UnitTests.Infrastructure;

public class ReplenishmentConfigurationTests
{
    private const string OrderCostKey = "Replenishment:OrderCost";
    private const string HoldingRateKey = "Replenishment:AnnualHoldingRate";

    private static ReplenishmentParameters Resolve(params (string Key, string? Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => setting.Value))
            .Build();

        using var provider = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddInfrastructure()
            .BuildServiceProvider();

        return provider.GetRequiredService<ReplenishmentParameters>();
    }

    [Fact]
    public void Parameters_WithoutConfiguration_ShouldUseTheDefaults()
    {
        Resolve().ShouldBe(ReplenishmentParameters.Default);
    }

    [Fact]
    public void Parameters_WithBlankValues_ShouldUseTheDefaults()
    {
        Resolve((OrderCostKey, ""), (HoldingRateKey, " ")).ShouldBe(ReplenishmentParameters.Default);
    }

    [Fact]
    public void Parameters_WithConfiguration_ShouldUseIt()
    {
        Resolve((OrderCostKey, "120.50"), (HoldingRateKey, "0.3")).ShouldBe(ReplenishmentParameters.Create(120.50m, 0.3m));
    }

    [Fact]
    public void Parameters_WithOnlyOneValue_ShouldKeepTheOtherDefault()
    {
        Resolve((OrderCostKey, "80")).ShouldBe(ReplenishmentParameters.Create(orderCost: 80m));
    }

    [Theory]
    [InlineData(OrderCostKey, "cinquenta")]
    [InlineData(OrderCostKey, "0")]
    [InlineData(OrderCostKey, "1,000")] // no thousands separator: it could also mean 1.000
    [InlineData(HoldingRateKey, "0,25")] // a decimal comma must not be read as 25
    [InlineData(HoldingRateKey, "25")]
    public void Parameters_WithInvalidValue_ShouldThrowNamingOnlyThatKey(string key, string value)
    {
        var exception = Should.Throw<InvalidOperationException>(() => Resolve((key, value)));

        exception.Message.ShouldContain(key);
        exception.Message.ShouldNotContain(key == OrderCostKey ? HoldingRateKey : OrderCostKey);
    }
}
