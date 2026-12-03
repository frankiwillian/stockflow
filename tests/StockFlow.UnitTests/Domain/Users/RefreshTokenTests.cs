using System.Buffers.Text;
using System.Security.Cryptography;
using StockFlow.Domain.Users;

namespace StockFlow.UnitTests.Domain.Users;

public class RefreshTokenTests
{
    private static readonly Guid SessionId = Guid.NewGuid();

    [Fact]
    public void Value_ShouldComeBackWithTheSameSessionAndHash()
    {
        var token = RefreshToken.New(SessionId);

        RefreshToken.TryParse(token.Value, out var parsed).ShouldBeTrue();

        parsed.SessionId.ShouldBe(SessionId);
        parsed.ComputeHash().ShouldBe(token.ComputeHash());
    }

    [Fact]
    public void ComputeHash_ShouldBeTheSha256OfTheSecret()
    {
        var token = RefreshToken.New(SessionId);

        // After the 16 bytes of the session id.
        token.ComputeHash().ShouldBe(SHA256.HashData(Base64Url.DecodeFromChars(token.Value)[16..]));
    }

    [Fact]
    public void TryParse_WithTheRightLengthAndOtherCharacters_ShouldFail()
    {
        var value = RefreshToken.New(SessionId).Value;

        RefreshToken.TryParse("!" + value[1..], out _).ShouldBeFalse();
        RefreshToken.TryParse(new string('=', value.Length), out _).ShouldBeFalse();
    }

    [Fact]
    public void New_ShouldNeverRepeatTheSecret() =>
        RefreshToken.New(SessionId).ComputeHash().ShouldNotBe(RefreshToken.New(SessionId).ComputeHash());

    [Fact]
    public void ToString_ShouldNotShowTheSecret()
    {
        var token = RefreshToken.New(SessionId);

        token.ToString().ShouldNotContain(token.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public void TryParse_WithAnythingElse_ShouldFail(string? value) => RefreshToken.TryParse(value, out _).ShouldBeFalse();

    [Fact]
    public void TryParse_WithAnotherLength_ShouldFail()
    {
        var value = RefreshToken.New(SessionId).Value;

        RefreshToken.TryParse(value[..^4], out _).ShouldBeFalse();
        RefreshToken.TryParse(value + "AAAA", out _).ShouldBeFalse();
    }
}
