using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Users;
using StockFlow.Domain.Companies;
using StockFlow.Domain.Users;

namespace StockFlow.UnitTests.Application.Users;

public class InitialUsersHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly Mock<IUserRepository> users = new();
    private readonly Mock<ICompanyRepository> companies = new();
    private readonly Mock<IPasswordHasher> passwords = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly FixedTimeProvider clock = new(Now);
    private readonly List<User> added = [];
    private readonly List<Company> addedCompanies = [];

    public InitialUsersHandlersTests()
    {
        passwords.Setup(p => p.Hash(It.IsAny<string>())).Returns((string password) => $"hash of {password}");
        users.Setup(u => u.Add(It.IsAny<User>())).Callback((User user) => added.Add(user));
        companies.Setup(c => c.Add(It.IsAny<Company>())).Callback((Company company) => addedCompanies.Add(company));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<bool> CreateFirstManagerAsync() =>
        new CreateFirstManagerHandler(users.Object, companies.Object, passwords.Object, unitOfWork.Object, clock)
            .HandleAsync(new CreateFirstManagerCommand(" Loja Centro ", "ana", "a long password"), Ct);

    private Task<Unit> CreateMissingAsync(params NewUser[] newUsers) =>
        new CreateMissingUsersHandler(users.Object, companies.Object, passwords.Object, unitOfWork.Object, clock)
            .HandleAsync(new CreateMissingUsersCommand(newUsers), Ct);

    private Company GivenCompany(string name)
    {
        var company = Company.Create(name, Now);
        companies.Setup(c => c.GetByNameAsync(name, It.IsAny<CancellationToken>())).ReturnsAsync(company);
        return company;
    }

    private void GivenUser(string userName) =>
        users.Setup(u => u.GetByUserNameAsync(userName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(User.Create(Guid.NewGuid(), userName, UserRole.Operator, "other hash", Now));

    [Fact]
    public async Task FirstManager_WithNoUsers_ShouldBeCreatedWithTheCompany()
    {
        (await CreateFirstManagerAsync()).ShouldBeTrue();

        var company = addedCompanies.ShouldHaveSingleItem();
        company.Name.ShouldBe("Loja Centro");
        var manager = added.ShouldHaveSingleItem();
        (manager.CompanyId, manager.UserName, manager.Role, manager.PasswordHash)
            .ShouldBe((company.Id, "ana", UserRole.Manager, "hash of a long password"));
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // The company that the migration gives to the data from before there were companies.
    [Fact]
    public async Task FirstManager_WithTheNameOfACompany_ShouldEnterIt()
    {
        var company = GivenCompany("Loja Centro");

        (await CreateFirstManagerAsync()).ShouldBeTrue();

        added.ShouldHaveSingleItem().CompanyId.ShouldBe(company.Id);
        addedCompanies.ShouldBeEmpty();
    }

    // Otherwise the setting would be a way back in for whoever can change it, or undo a later change of the user.
    [Fact]
    public async Task FirstManager_WithAnyUser_ShouldNotBeCreated()
    {
        users.Setup(u => u.AnyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await CreateFirstManagerAsync()).ShouldBeFalse();

        added.ShouldBeEmpty();
        addedCompanies.ShouldBeEmpty();
    }

    [Fact]
    public async Task MissingUsers_ShouldCreateOnlyWhoDoesNotExist()
    {
        GivenUser("operador");
        var company = GivenCompany("A");

        await CreateMissingAsync(new("A", "operador", "x", UserRole.Operator), new("A", "gestor", "y", UserRole.Manager));

        var user = added.ShouldHaveSingleItem();
        (user.CompanyId, user.UserName).ShouldBe((company.Id, "gestor"));
        addedCompanies.ShouldBeEmpty();
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MissingUsers_ShouldCreateEachCompanyOnce()
    {
        await CreateMissingAsync(
            new("A", "operador", "x", UserRole.Operator),
            new("B", "gestor2", "x", UserRole.Manager),
            new("A", "gestor", "x", UserRole.Manager));

        addedCompanies.Select(c => c.Name).ShouldBe(["A", "B"]);
        var (a, b) = (addedCompanies[0].Id, addedCompanies[1].Id);
        added.Select(u => (u.UserName, u.CompanyId)).ShouldBe([("operador", a), ("gestor", a), ("gestor2", b)]);
    }

    [Fact]
    public async Task MissingUsers_WithNobodyMissing_ShouldNotCreateTheCompany()
    {
        GivenUser("operador");

        await CreateMissingAsync(new NewUser("A", "operador", "x", UserRole.Operator));

        addedCompanies.ShouldBeEmpty();
    }
}
