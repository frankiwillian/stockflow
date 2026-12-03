using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Auth;
using StockFlow.Domain.Companies;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Security;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>How the first people get in. Each test needs a database without users.</summary>
public class InitialUsersTests(SqlServerFixture server) : IAsyncLifetime
{
    private const string Password = "a first password";

    private readonly IsolatedDatabaseFixture database = new(server) { WithCompanies = false };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => database.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        await database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private static Dictionary<string, string> FirstManager(string userName = "ana", string password = Password, string company = "Loja Centro") => new()
    {
        [InitialUsers.FirstManagerCompanyKey] = company,
        [InitialUsers.FirstManagerUserNameKey] = userName,
        [InitialUsers.FirstManagerPasswordKey] = password,
    };

    private async Task<List<User>> UsersAsync()
    {
        await using var context = database.CreateContext();
        return await context.Users.OrderBy(u => u.UserName).ToListAsync(Ct);
    }

    private async Task<List<(string User, string Company)>> CompaniesOfUsersAsync()
    {
        await using var context = database.CreateContext();
        var rows = await context.Users.Join(context.Companies, u => u.CompanyId, c => c.Id, (u, c) => new { u.UserName, c.Name })
            .OrderBy(row => row.UserName).ToListAsync(Ct);
        return [.. rows.Select(row => (row.UserName, row.Name))];
    }

    [Fact]
    public async Task Development_ShouldCreateTheTestUsersOnce()
    {
        for (var i = 0; i < 2; i++)
        {
            await using var factory = new ApiFactory(database.ConnectionString);
            using var client = factory.CreateClient();
        }

        (await UsersAsync()).Select(u => (u.UserName, u.Role))
            .ShouldBe([("comprador", UserRole.Buyer), ("gestor", UserRole.Manager), ("gestor2", UserRole.Manager), ("operador", UserRole.Operator)]);
        (await CompaniesOfUsersAsync()).ShouldBe(
            [("comprador", "Empresa 1"), ("gestor", "Empresa 1"), ("gestor2", "Empresa 2"), ("operador", "Empresa 1")]);
    }

    [Fact]
    public async Task OutsideDevelopment_ShouldCreateNobodyByDefault()
    {
        await using var factory = new ApiFactory(database.ConnectionString, environment: "Production");
        using var client = factory.CreateClient();

        (await UsersAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task FirstManager_ShouldLogIn()
    {
        await using var factory = new ApiFactory(database.ConnectionString, FirstManager(), environment: "Production");
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { userName = "ana", password = Password }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await UsersAsync()).ShouldHaveSingleItem().Role.ShouldBe(UserRole.Manager);
        (await CompaniesOfUsersAsync()).ShouldBe([("ana", "Loja Centro")]);
    }

    [Fact]
    public async Task FirstManager_WithUsersAlready_ShouldChangeNothing()
    {
        await using (var context = database.CreateContext())
        {
            var company = Company.Create("Loja Norte", DateTimeOffset.UtcNow);
            context.Companies.Add(company);
            context.Users.Add(User.Create(company.Id, "bia", UserRole.Operator, new PasswordHasher().Hash(Password), DateTimeOffset.UtcNow));
            await context.SaveChangesAsync(Ct);
        }

        await using var factory = new ApiFactory(database.ConnectionString, FirstManager(), environment: "Production");
        using var client = factory.CreateClient();

        (await UsersAsync()).ShouldHaveSingleItem().UserName.ShouldBe("bia");
        (await CompaniesOfUsersAsync()).ShouldBe([("bia", "Loja Norte")]);
    }

    [Theory]
    [InlineData("ana", Password, "")]
    [InlineData("ana", Password, " ")]
    [InlineData("", "", "Loja Centro")]
    [InlineData("ana", "")]
    [InlineData("", Password)]
    [InlineData("ana", "tiny-secret")]
    [InlineData("ana maria", Password)]
    [InlineData("system", Password)]
    public async Task FirstManager_WithInvalidConfiguration_ShouldNotStartNorShowThePassword(
        string userName, string password, string company = "Loja Centro")
    {
        await using var factory = new ApiFactory(database.ConnectionString, FirstManager(userName, password, company), environment: "Production");

        var exception = Should.Throw<InvalidOperationException>(() => factory.CreateClient());

        exception.Message.ShouldContain("FirstManager");
        if (password.Length > 0)
        {
            exception.ToString().ShouldNotContain(password);
        }

        (await UsersAsync()).ShouldBeEmpty();
    }
}
