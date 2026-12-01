namespace StockFlow.IntegrationTests;

public class SmokeTests
{
    [Fact]
    public void ApiAssembly_ShouldLoad() =>
        typeof(Program).Assembly.GetName().Name.ShouldBe("StockFlow.Api");
}
