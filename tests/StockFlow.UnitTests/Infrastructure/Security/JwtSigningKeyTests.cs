using Microsoft.Extensions.Configuration;
using StockFlow.Infrastructure.Security;

namespace StockFlow.UnitTests.Infrastructure.Security;

public class JwtSigningKeyTests
{
    private static JwtSigningKey Create(string? value, bool isDevelopment) => JwtSigningKey.Create(
        new ConfigurationBuilder().AddInMemoryCollection([new(JwtSigningKey.ConfigurationKey, value)]).Build(), isDevelopment);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Key_WithConfiguration_ShouldUseIt(bool isDevelopment)
    {
        var key = Create("0123456789abcdef0123456789abcdef", isDevelopment);

        key.IsGenerated.ShouldBeFalse();
        key.SecurityKey.Key.ShouldBe("0123456789abcdef0123456789abcdef"u8.ToArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Key_WithoutConfigurationInDevelopment_ShouldBeGenerated(string? value)
    {
        var key = Create(value, isDevelopment: true);

        key.IsGenerated.ShouldBeTrue();
        key.SecurityKey.Key.ShouldNotBe(Create(value, isDevelopment: true).SecurityKey.Key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Key_WithoutConfigurationElsewhere_ShouldThrow(string? value) =>
        Should.Throw<InvalidOperationException>(() => Create(value, isDevelopment: false)).Message.ShouldContain("Jwt:Key");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Key_TooShort_ShouldThrowWithoutShowingIt(bool isDevelopment)
    {
        var exception = Should.Throw<InvalidOperationException>(() => Create("0123456789abcdef0123456789abcde", isDevelopment));

        exception.Message.ShouldContain("32 bytes");
        exception.Message.ShouldNotContain("0123456789");
    }
}
