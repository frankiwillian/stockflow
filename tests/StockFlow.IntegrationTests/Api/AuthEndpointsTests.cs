using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StockFlow.Api.Auth;
using StockFlow.Application.Users;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Security;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

public class AuthEndpointsTests : ApiTestBase
{
    private readonly SqlServerFixture _database;

    public AuthEndpointsTests(SqlServerFixture database) : base(database) => _database = database;

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string userName, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { userName, password }, Json, Ct);

    private static Task<HttpResponseMessage> PostRefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken }, Json, Ct);

    private static async Task<TokenResponse> ReadTokensAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>(Json, Ct))!;
    }

    private static async Task<TokenResponse> LoginAsync(HttpClient client, string userName = "operador") =>
        await ReadTokensAsync(await PostLoginAsync(client, userName, InitialUsers.TestPassword));

    private static async Task<HttpResponseMessage> GetProductsAsync(HttpClient client, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/products");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(request, Ct);
    }

    private static async Task ShouldBeRefusedAsync(HttpResponseMessage response, string code) =>
        CodeOf(await ReadProblemAsync(response, HttpStatusCode.Unauthorized)).ShouldBe(code);

    [Theory]
    [InlineData("operador", UserRole.Operator)]
    [InlineData("comprador", UserRole.Buyer)]
    [InlineData("Gestor", UserRole.Manager)]
    public async Task Login_WithATestUser_ShouldAnswerTokensThatWork(string userName, UserRole role)
    {
        using var client = CreateAnonymousClient();

        var tokens = await LoginAsync(client, userName);

        (tokens.UserName, tokens.Role).ShouldBe((userName.ToLowerInvariant(), role));
        tokens.AccessTokenExpiresAt.ShouldBe(DateTimeOffset.UtcNow.AddMinutes(15), TimeSpan.FromMinutes(1));
        tokens.RefreshTokenExpiresAt.ShouldBe(DateTimeOffset.UtcNow.AddDays(7), TimeSpan.FromMinutes(1));
        (await GetProductsAsync(client, tokens.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("gestor", "wrong")]
    [InlineData("gestor", "stockflow-DEMO-2026")]
    [InlineData("ninguem", InitialUsers.TestPassword)]
    public async Task Login_WithWrongCredentials_ShouldReturn401(string userName, string password)
    {
        using var client = CreateAnonymousClient();

        await ShouldBeRefusedAsync(await PostLoginAsync(client, userName, password), "auth.invalid_credentials");
    }

    [Fact]
    public async Task Login_WithoutPassword_ShouldReturn400()
    {
        using var client = CreateAnonymousClient();

        CodeOf(await ReadProblemAsync(await PostLoginAsync(client, "gestor", ""), HttpStatusCode.BadRequest)).ShouldBe("request.validation");
    }

    [Fact]
    public async Task Login_AfterTooManyAttempts_ShouldReturn429AndLeaveTheRestWorking()
    {
        using var client = CreateAnonymousClient();
        var tokens = await LoginAsync(client);
        for (var i = 1; i < AuthExtensions.LoginAttemptsPerMinute; i++)
        {
            (await PostLoginAsync(client, "", "")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        // Even with the right password.
        var blocked = await PostLoginAsync(client, "gestor", InitialUsers.TestPassword);

        CodeOf(await ReadProblemAsync(blocked, HttpStatusCode.TooManyRequests)).ShouldBe("auth.too_many_attempts");
        blocked.Headers.RetryAfter!.Delta!.Value.ShouldBeInRange(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
        (await GetProductsAsync(client, tokens.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ReadTokensAsync(await PostRefreshAsync(client, tokens.RefreshToken));
    }

    [Fact]
    public async Task Refresh_ShouldAnswerNewTokensThatWork()
    {
        using var client = CreateAnonymousClient();
        var first = await LoginAsync(client);

        var second = await ReadTokensAsync(await PostRefreshAsync(client, first.RefreshToken));

        second.RefreshToken.ShouldNotBe(first.RefreshToken);
        (second.UserName, second.Role).ShouldBe(("operador", UserRole.Operator));
        (await GetProductsAsync(client, second.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ReadTokensAsync(await PostRefreshAsync(client, second.RefreshToken));
    }

    [Fact]
    public async Task Refresh_WithAReplacedToken_ShouldEndTheSessionForBoth()
    {
        using var client = CreateAnonymousClient();
        var stolen = await LoginAsync(client);
        var other = await LoginAsync(client);
        var newest = await ReadTokensAsync(await PostRefreshAsync(client, stolen.RefreshToken));

        await ShouldBeRefusedAsync(await PostRefreshAsync(client, stolen.RefreshToken), "auth.invalid_refresh_token");

        await ShouldBeRefusedAsync(await PostRefreshAsync(client, newest.RefreshToken), "auth.invalid_refresh_token");
        await ReadTokensAsync(await PostRefreshAsync(client, other.RefreshToken));
    }

    [Fact]
    public async Task Refresh_AtOnceWithTheSameToken_ShouldWorkOnlyOnce()
    {
        using var client = CreateAnonymousClient();
        var tokens = await LoginAsync(client);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostRefreshAsync(client, tokens.RefreshToken)));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.OK)
            .ShouldAllBe(r => r.StatusCode == HttpStatusCode.Conflict || r.StatusCode == HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_ShouldEndOnlyThatSession()
    {
        using var client = CreateAnonymousClient();
        var leaving = await LoginAsync(client);
        var staying = await LoginAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leaving.AccessToken);

        (await client.SendAsync(request, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldBeRefusedAsync(await PostRefreshAsync(client, leaving.RefreshToken), "auth.invalid_refresh_token");
        await ReadTokensAsync(await PostRefreshAsync(client, staying.RefreshToken));
    }

    [Fact]
    public async Task Logout_AtOnceWithARefresh_ShouldAlwaysEndTheSession()
    {
        using var client = CreateAnonymousClient();
        var user = User.Create(TestCompanies.First, $"u-{Guid.NewGuid():N}", UserRole.Operator, "unused", DateTimeOffset.UtcNow);
        var sessions = Enumerable.Range(0, 20).Select(_ => UserSession.Start(user.Id, DateTimeOffset.UtcNow)).ToList();
        await using (var context = _database.CreateContext())
        {
            context.Add(user);
            context.AddRange(sessions.Select(s => s.Session));
            await context.SaveChangesAsync(Ct);
        }

        foreach (var (session, token) in sessions)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", Services.GetRequiredService<IAccessTokenIssuer>().Issue(user, session.Id).Value);

            var refreshing = PostRefreshAsync(client, token.Value);
            var leaving = client.SendAsync(request, Ct);
            var refreshed = await refreshing;

            (await leaving).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            var newest = refreshed.StatusCode == HttpStatusCode.OK ? (await ReadTokensAsync(refreshed)).RefreshToken : token.Value;
            await ShouldBeRefusedAsync(await PostRefreshAsync(client, newest), "auth.invalid_refresh_token");
        }
    }

    [Fact]
    public async Task Database_ShouldKeepNeitherThePasswordNorTheRefreshToken()
    {
        using var client = CreateAnonymousClient();
        var tokens = await LoginAsync(client);
        RefreshToken.TryParse(tokens.RefreshToken, out var refreshToken).ShouldBeTrue();
        await using var context = _database.CreateContext();

        var session = await context.UserSessions.SingleAsync(s => s.Id == refreshToken.SessionId, Ct);
        var user = await context.Users.SingleAsync(u => u.Id == session.UserId, Ct);

        var secret = Base64Url.DecodeFromChars(tokens.RefreshToken)[16..];
        session.TokenHash.ShouldBe(SHA256.HashData(secret));
        user.PasswordHash.ShouldNotContain(InitialUsers.TestPassword);
    }

    [Fact]
    public async Task Login_ShouldDeleteTheEndedSessionsOfThatUserOnly()
    {
        using var client = CreateAnonymousClient();
        await LoginAsync(client);
        await using var context = _database.CreateContext();
        var user = User.Create(TestCompanies.First, $"u-{Guid.NewGuid():N}", UserRole.Operator, new PasswordHasher().Hash(InitialUsers.TestPassword), DateTimeOffset.UtcNow);
        var other = User.Create(TestCompanies.First, $"u-{Guid.NewGuid():N}", UserRole.Operator, "unused", DateTimeOffset.UtcNow);
        var now = DateTimeOffset.UtcNow;
        var expired = UserSession.Start(user.Id, now.AddDays(-8)).Session;
        var revoked = UserSession.Start(user.Id, now).Session;
        revoked.Revoke(now);
        var active = UserSession.Start(user.Id, now).Session;
        var ofOther = UserSession.Start(other.Id, now.AddDays(-8)).Session;
        context.AddRange(user, other, expired, revoked, active, ofOther);
        await context.SaveChangesAsync(Ct);

        await LoginAsync(client, user.UserName);

        var left = await context.UserSessions.AsNoTracking().Where(s => s.UserId == user.Id || s.UserId == other.Id).Select(s => s.Id).ToListAsync(Ct);
        left.Count.ShouldBe(3);
        left.ShouldContain(active.Id);
        left.ShouldContain(ofOther.Id);
    }

    [Fact]
    public async Task AccessToken_ExpiredForgedOrFromAnotherKey_ShouldReturn401()
    {
        using var client = CreateAnonymousClient();
        var user = User.Create(TestCompanies.First, "gestor", UserRole.Manager, "unused", DateTimeOffset.UtcNow);
        var key = Services.GetRequiredService<JwtSigningKey>();
        var otherKey = JwtSigningKey.Create(new ConfigurationBuilder().Build(), isDevelopment: true);
        var valid = new AccessTokenIssuer(key, TimeProvider.System).Issue(user, Guid.NewGuid()).Value;
        var parts = valid.Split('.');

        var refused = new Dictionary<string, string>
        {
            // 15 minutes of life and 30 seconds of tolerance.
            ["expired"] = new AccessTokenIssuer(key, new FixedClock(DateTimeOffset.UtcNow.AddMinutes(-16))).Issue(user, Guid.NewGuid()).Value,
            ["another key"] = new AccessTokenIssuer(otherKey, TimeProvider.System).Issue(user, Guid.NewGuid()).Value,
            // {"alg":"none","typ":"JWT"}
            ["no signature"] = $"eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.{parts[1]}.",
            ["garbage"] = "abc",
        };

        (await GetProductsAsync(client, valid)).StatusCode.ShouldBe(HttpStatusCode.OK);
        foreach (var (name, token) in refused)
        {
            var response = await GetProductsAsync(client, token);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, name);
            await ShouldBeRefusedAsync(response, "auth.unauthenticated");
        }
    }

    // Issued before the users had companies: there is nobody to answer for. A refresh gives a new one.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-id")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task AccessToken_WithoutAValidCompany_ShouldReturn401(string? company)
    {
        using var client = CreateAnonymousClient();
        var claims = new Dictionary<string, object>
        {
            [AccessTokenClaims.UserId] = Guid.NewGuid().ToString(),
            [AccessTokenClaims.UserName] = "gestor",
            [AccessTokenClaims.Role] = nameof(UserRole.Manager),
            [AccessTokenClaims.SessionId] = Guid.NewGuid().ToString(),
        };
        if (company is not null)
        {
            claims[AccessTokenClaims.CompanyId] = company;
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtNames.Issuer,
            Audience = JwtNames.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = claims,
            SigningCredentials = new SigningCredentials(Services.GetRequiredService<JwtSigningKey>().SecurityKey, SecurityAlgorithms.HmacSha256),
        });

        await ShouldBeRefusedAsync(await GetProductsAsync(client, token), "auth.unauthenticated");
    }
}
