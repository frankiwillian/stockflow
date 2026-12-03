using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Auth;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Security;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>How the first people get in. Each test needs a database without users.</summary>
public class InitialUsersTests(SqlServerFixture server) : IAsyncLifetime
{
    private const string Password = "a first password";

    private readonly IsolatedDatabaseFixture database = new(server);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => database.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        await database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private static Dictionary<string, string> FirstManager(string userName = "ana", string password = Password) => new()
    {
        [InitialUsers.FirstManagerUserNameKey] = userName,
        [InitialUsers.FirstManagerPasswordKey] = password,
    };

    private async Task<List<User>> UsersAsync()
    {
        await using var context = database.CreateContext();
        return await context.Users.OrderBy(u => u.UserName).ToListAsync(Ct);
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
            .ShouldBe([("comprador", UserRole.Buyer), ("gestor", UserRole.Manager), ("operador", UserRole.Operator)]);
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
    }

    [Fact]
    public async Task FirstManager_WithUsersAlready_ShouldChangeNothing()
    {
        await using (var context = database.CreateContext())
        {
            context.Users.Add(User.Create("bia", UserRole.Operator, new PasswordHasher().Hash(Password), DateTimeOffset.UtcNow));
            await context.SaveChangesAsync(Ct);
        }

        await using var factory = new ApiFactory(database.ConnectionString, FirstManager(), environment: "Production");
        using var client = factory.CreateClient();

        (await UsersAsync()).ShouldHaveSingleItem().UserName.ShouldBe("bia");
    }

    [Theory]
    [InlineData("ana", "")]
    [InlineData("", Password)]
    [InlineData("ana", "tiny-secret")]
    [InlineData("ana maria", Password)]
    [InlineData("system", Password)]
    public async Task FirstManager_WithInvalidConfiguration_ShouldNotStartNorShowThePassword(string userName, string password)
    {
        await using var factory = new ApiFactory(database.ConnectionString, FirstManager(userName, password), environment: "Production");

        var exception = Should.Throw<InvalidOperationException>(() => factory.CreateClient());

        exception.Message.ShouldContain("FirstManager");
        if (password.Length > 0)
        {
            exception.ToString().ShouldNotContain(password);
        }

        (await UsersAsync()).ShouldBeEmpty();
    }
}
