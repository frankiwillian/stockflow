using StockFlow.Infrastructure.Security;

namespace StockFlow.UnitTests.Infrastructure.Security;

public class PasswordHasherTests
{
    private readonly PasswordHasher hasher = new();

    [Fact]
    public void Hash_ShouldVerifyOnlyTheSamePassword()
    {
        var hash = hasher.Hash("a right password");

        hash.ShouldNotContain("a right password");
        hasher.Verify(hash, "a right password").ShouldBeTrue();
        hasher.Verify(hash, "A right password").ShouldBeFalse();
    }

    [Fact]
    public void Hash_ShouldBeSalted() => hasher.Hash("same").ShouldNotBe(hasher.Hash("same"));

    [Fact]
    public void Verify_WithoutHash_ShouldBeFalse() => hasher.Verify(null, "a right password").ShouldBeFalse();
}
