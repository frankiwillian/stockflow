using StockFlow.Infrastructure.Messaging;

namespace StockFlow.UnitTests.Infrastructure.Messaging;

public class RabbitMqOptionsTests
{
    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 30)]
    [InlineData(2, 120)]
    public void NextRetryDelay_WithAttemptsLeft_ShouldFollowTheConfiguredDelays(int retriesSoFar, int expectedSeconds) =>
        new RabbitMqOptions().NextRetryDelay(retriesSoFar).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));

    [Theory]
    [InlineData(3)]
    [InlineData(50)]
    public void NextRetryDelay_AfterTheLastAttempt_ShouldBeNull(int retriesSoFar) =>
        new RabbitMqOptions().NextRetryDelay(retriesSoFar).ShouldBeNull();

    [Fact]
    public void NextRetryDelay_WithoutDelays_ShouldNeverRetry() =>
        new RabbitMqOptions { RetryDelays = [] }.NextRetryDelay(0).ShouldBeNull();

    [Theory]
    [InlineData(5_000, "stock.retry.5s")]
    [InlineData(120_000, "stock.retry.120s")]
    [InlineData(200, "stock.retry.200ms")]
    [InlineData(1_500, "stock.retry.1500ms")]
    public void RetryQueue_ShouldCarryTheDelayInItsName(int milliseconds, string expected) =>
        RabbitMqTopology.RetryQueue("stock", TimeSpan.FromMilliseconds(milliseconds)).ShouldBe(expected);
}
