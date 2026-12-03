using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Users;
using StockFlow.Domain.Users;

namespace StockFlow.UnitTests.Application.Users;

public class InitialUsersHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly Mock<IUserRepository> users = new();
    private readonly Mock<IPasswordHasher> passwords = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly FixedTimeProvider clock = new(Now);
    private readonly List<User> added = [];

    public InitialUsersHandlersTests()
    {
        passwords.Setup(p => p.Hash(It.IsAny<string>())).Returns((string password) => $"hash of {password}");
        users.Setup(u => u.Add(It.IsAny<User>())).Callback((User user) => added.Add(user));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<bool> CreateFirstManagerAsync() =>
        new CreateFirstManagerHandler(users.Object, passwords.Object, unitOfWork.Object, clock)
            .HandleAsync(new CreateFirstManagerCommand("ana", "a long password"), Ct);

    private Task<Unit> CreateMissingAsync(params NewUser[] newUsers) =>
        new CreateMissingUsersHandler(users.Object, passwords.Object, unitOfWork.Object, clock)
            .HandleAsync(new CreateMissingUsersCommand(newUsers), Ct);

    [Fact]
    public async Task FirstManager_WithNoUsers_ShouldBeCreated()
    {
        (await CreateFirstManagerAsync()).ShouldBeTrue();

        var manager = added.ShouldHaveSingleItem();
        (manager.UserName, manager.Role, manager.PasswordHash).ShouldBe(("ana", UserRole.Manager, "hash of a long password"));
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // Otherwise the setting would be a way back in for whoever can change it, or undo a later change of the user.
    [Fact]
    public async Task FirstManager_WithAnyUser_ShouldNotBeCreated()
    {
        users.Setup(u => u.AnyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await CreateFirstManagerAsync()).ShouldBeFalse();

        added.ShouldBeEmpty();
    }

    [Fact]
    public async Task MissingUsers_ShouldCreateOnlyWhoDoesNotExist()
    {
        users.Setup(u => u.GetByUserNameAsync("operador", It.IsAny<CancellationToken>()))
            .ReturnsAsync(User.Create("operador", UserRole.Operator, "other hash", Now));

        await CreateMissingAsync(new("operador", "x", UserRole.Operator), new("gestor", "y", UserRole.Manager));

        added.ShouldHaveSingleItem().UserName.ShouldBe("gestor");
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
