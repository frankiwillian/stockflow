using System.Net;
using System.Net.Http.Headers;
using System.Text;
using StockFlow.Api.Auth;
using StockFlow.Api.Jobs;
using StockFlow.Domain.Users;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

public class JobsDashboardTests(SqlServerFixture database) : ApiTestBase(database)
{
    private const string OwnPassword = "a-password-of-the-operation";

    private readonly string _connectionString = database.ConnectionString;

    private static Dictionary<string, string> Settings(string userName, string password) => new()
    {
        [JobsDashboardAccess.UserNameKey] = userName,
        [JobsDashboardAccess.PasswordKey] = password,
    };

    private static async Task<HttpResponseMessage> OpenAsync(HttpClient client, string? credentials, string path = "/jobs")
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (credentials is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
        }

        return await client.SendAsync(request, Ct);
    }

    [Fact]
    public async Task Dashboard_InDevelopment_ShouldOpenWithThePublicPassword()
    {
        using var client = CreateAnonymousClient();

        var response = await OpenAsync(client, $"{JobsDashboardAccess.TestUserName}:{InitialUsers.TestPassword}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await response.Content.ReadAsStringAsync(Ct);
        page.ShouldContain("StockFlow jobs");
        page.ShouldNotContain("Server:"); // where the database is
    }

    [Theory]
    [InlineData(null)]
    [InlineData("operacao:wrong")]
    [InlineData("someone:StockFlow-demo-2026")]
    [InlineData("operacao")]
    [InlineData("gestor:StockFlow-demo-2026")] // a person of a company
    public async Task Dashboard_WithoutTheRightPassword_ShouldAskForIt(string? credentials)
    {
        using var client = CreateAnonymousClient();

        foreach (var path in new[] { "/jobs", "/jobs/recurring", "/jobs/stats" })
        {
            var response = await OpenAsync(client, credentials, path);

            CodeOf(await ReadProblemAsync(response, HttpStatusCode.Unauthorized)).ShouldBe("auth.unauthenticated");
            response.Headers.WwwAuthenticate.ShouldHaveSingleItem().Scheme.ShouldBe("Basic");
        }
    }

    [Fact]
    public async Task Dashboard_WithHeaderThatIsNotBase64_ShouldAskForThePassword()
    {
        using var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", "***");

        (await client.GetAsync("/jobs", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Dashboard_WithTheTokenOfAManager_ShouldBeRefused()
    {
        using var manager = CreateClientAs(UserRole.Manager);

        (await manager.GetAsync("/jobs", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PasswordOfTheDashboard_ShouldNotOpenTheApi()
    {
        using var client = CreateAnonymousClient();

        var response = await OpenAsync(client, $"{JobsDashboardAccess.TestUserName}:{InitialUsers.TestPassword}", "/api/products");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Dashboard_AfterTooManyWrongPasswords_ShouldStopTrying()
    {
        await using var factory = new ApiFactory(_connectionString);
        using var client = factory.CreateClient();
        var right = $"{JobsDashboardAccess.TestUserName}:{InitialUsers.TestPassword}";

        // The right password does not count, however many pages are opened.
        for (var i = 0; i < JobsDashboardAccess.AttemptsPerMinute + 5; i++)
        {
            (await OpenAsync(client, right, "/jobs")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        for (var i = 1; i < JobsDashboardAccess.AttemptsPerMinute; i++)
        {
            (await OpenAsync(client, "operacao:wrong")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        await OpenAsync(client, "operacao:wrong");
        var blocked = await OpenAsync(client, right);
        blocked.Headers.RetryAfter.ShouldNotBeNull();
        CodeOf(await ReadProblemAsync(blocked, HttpStatusCode.TooManyRequests)).ShouldBe("auth.too_many_attempts");
    }

    [Fact]
    public async Task Dashboard_OutsideDevelopmentWithoutConfiguration_ShouldNotExist()
    {
        await using var factory = new ApiFactory(_connectionString, environment: "Testing");
        using var client = factory.CreateClient();

        var response = await OpenAsync(client, $"{JobsDashboardAccess.TestUserName}:{InitialUsers.TestPassword}");
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ShouldHaveSingleItem().Scheme.ShouldBe("Bearer");

        using var manager = factory.CreateClientAs(UserRole.Manager);
        (await manager.GetAsync("/jobs", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Dashboard_OutsideDevelopmentWithConfiguration_ShouldOpenOnlyWithIt()
    {
        await using var factory = new ApiFactory(_connectionString, Settings("ops", OwnPassword), environment: "Testing");
        using var client = factory.CreateClient();

        (await OpenAsync(client, $"ops:{OwnPassword}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await OpenAsync(client, $"{JobsDashboardAccess.TestUserName}:{InitialUsers.TestPassword}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("ops", "", JobsDashboardAccess.PasswordKey)]
    [InlineData("", OwnPassword, JobsDashboardAccess.UserNameKey)]
    [InlineData("ops", "short", JobsDashboardAccess.PasswordKey)]
    [InlineData("o:ps", OwnPassword, JobsDashboardAccess.UserNameKey)]
    public async Task Api_WithInvalidDashboardConfiguration_ShouldNotStart(string userName, string password, string key)
    {
        await using var factory = new ApiFactory(_connectionString, Settings(userName, password), environment: "Testing");

        Should.Throw<InvalidOperationException>(() => factory.CreateClient()).Message.ShouldContain(key);
    }
}
