namespace StockFlow.IntegrationTests.Api;

public class StartupTests
{
    // Outside Development the Api does not touch the database on startup, so this one never has to exist.
    private const string UnusedConnectionString = "Server=unused;Database=unused";

    [Fact]
    public async Task Api_WithInvalidReplenishmentParameter_ShouldNotStart()
    {
        await using var factory = new ApiFactory(
            UnusedConnectionString,
            new Dictionary<string, string> { ["Replenishment:AnnualHoldingRate"] = "25" },
            environment: "Testing");

        var exception = Should.Throw<InvalidOperationException>(() => factory.CreateClient());

        exception.Message.ShouldContain("Replenishment:AnnualHoldingRate");
    }

    [Fact]
    public async Task Api_WithoutReplenishmentParameters_ShouldStart()
    {
        await using var factory = new ApiFactory(UnusedConnectionString, environment: "Testing");

        Should.NotThrow(() => factory.CreateClient());
    }

    // The demonstration has public users, but its tokens need a key that nobody else knows.
    [Theory]
    [InlineData("Testing")]
    [InlineData("Demo")]
    public async Task Api_WithoutJwtKeyOutsideDevelopment_ShouldNotStart(string environment)
    {
        await using var factory = new ApiFactory(
            UnusedConnectionString,
            new Dictionary<string, string> { ["Jwt:Key"] = "" },
            environment: environment);

        Should.Throw<InvalidOperationException>(() => factory.CreateClient()).Message.ShouldContain("Jwt:Key");
    }
}
