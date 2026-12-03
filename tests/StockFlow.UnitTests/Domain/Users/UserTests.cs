using StockFlow.Domain.Common;
using StockFlow.Domain.Users;

namespace StockFlow.UnitTests.Domain.Users;

public class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_ShouldKeepTheRoleAndTheHash()
    {
        var user = User.Create("comprador", UserRole.Buyer, "hash", Now);

        user.Id.ShouldNotBe(Guid.Empty);
        user.UserName.ShouldBe("comprador");
        user.Role.ShouldBe(UserRole.Buyer);
        user.PasswordHash.ShouldBe("hash");
        user.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_ShouldNormalizeTheUserName() =>
        User.Create("  Ana.Souza@Loja ", UserRole.Operator, "hash", Now).UserName.ShouldBe("ana.souza@loja");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ana souza")]
    [InlineData("ana\nsouza")]
    [InlineData("<b>ana</b>")]
    public void Create_WithInvalidUserName_ShouldThrow(string? userName) =>
        Should.Throw<DomainException>(() => User.Create(userName!, UserRole.Operator, "hash", Now))
            .Code.ShouldBe("user.invalid_user_name");

    [Fact]
    public void Create_WithUserNameAtTheLimit_ShouldWork_AndOneMoreShouldThrow()
    {
        User.Create(new string('a', User.UserNameMaxLength), UserRole.Operator, "hash", Now).UserName.Length.ShouldBe(User.UserNameMaxLength);

        Should.Throw<DomainException>(() => User.Create(new string('a', User.UserNameMaxLength + 1), UserRole.Operator, "hash", Now))
            .Code.ShouldBe("user.invalid_user_name");
    }

    // The worker signs its own records as "system": a person with that name would blur the audit trail.
    [Theory]
    [InlineData("system")]
    [InlineData("SYSTEM")]
    [InlineData("anonymous")]
    public void Create_WithReservedUserName_ShouldThrow(string userName) =>
        Should.Throw<DomainException>(() => User.Create(userName, UserRole.Manager, "hash", Now))
            .Code.ShouldBe("user.reserved_user_name");

    [Fact]
    public void Create_WithUnknownRole_ShouldThrow() =>
        Should.Throw<DomainException>(() => User.Create("ana", (UserRole)9, "hash", Now)).Code.ShouldBe("user.invalid_role");

    [Fact]
    public void Create_WithoutHash_ShouldThrow() =>
        Should.Throw<ArgumentException>(() => User.Create("ana", UserRole.Operator, " ", Now));
}
