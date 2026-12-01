using StockFlow.Api.Observability;

namespace StockFlow.UnitTests.Api;

public class CorrelationIdTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("0193a8f2-6c1e-7a4b-9d3e-2f6b8c0a1e57")]
    [InlineData("req_42.retry-1")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901234")] // 64
    public void IsValid_WithSafeValue_ShouldBeTrue(string value)
    {
        CorrelationId.IsValid(value).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345")] // 65
    [InlineData("has space")]
    [InlineData("line\nbreak")]
    [InlineData("tab\tchar")]
    [InlineData("<script>")]
    [InlineData("açaí")]
    public void IsValid_WithUnsafeValue_ShouldBeFalse(string? value)
    {
        CorrelationId.IsValid(value).ShouldBeFalse();
    }

    [Fact]
    public void New_ShouldBeValidAndUnique()
    {
        var first = CorrelationId.New();
        var second = CorrelationId.New();

        CorrelationId.IsValid(first).ShouldBeTrue();
        first.ShouldNotBe(second);
    }
}
