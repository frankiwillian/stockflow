using System.Net;
using System.Net.Http.Json;
using StockFlow.Api.Auth;
using StockFlow.Api.Observability;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>The public demonstration: the Api behind the proxy of the cloud, called by a panel on another domain.</summary>
public class BehindProxyTests(SqlServerFixture database)
{
    private const string Panel = "https://painel.example";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ApiFactory CreateApi(Dictionary<string, string> settings) => new(database.ConnectionString, settings);

    private static async Task<HttpResponseMessage> PostEmptyLoginAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { userName = "", password = "" }),
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        return await client.SendAsync(request, Ct);
    }

    private static async Task UseAllLoginAttemptsAsync(HttpClient client, string forwardedFor)
    {
        for (var i = 0; i < AuthExtensions.LoginAttemptsPerMinute; i++)
        {
            (await PostEmptyLoginAsync(client, forwardedFor)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await PostEmptyLoginAsync(client, forwardedFor)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    // Behind the proxy every request comes from its address: one visitor would block the login of everybody.
    [Fact]
    public async Task LoginLimit_BehindTheProxy_ShouldCountEachVisitor()
    {
        await using var api = CreateApi(new() { ["FORWARDEDHEADERS_ENABLED"] = "true" });
        using var client = api.CreateClient();

        await UseAllLoginAttemptsAsync(client, "203.0.113.1");

        (await PostEmptyLoginAsync(client, "203.0.113.2")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    // The visitor can write the header too: only the address that the proxy adds, the last one, counts.
    [Fact]
    public async Task LoginLimit_BehindTheProxy_ShouldIgnoreAddressesMadeUpByTheVisitor()
    {
        await using var api = CreateApi(new() { ["FORWARDEDHEADERS_ENABLED"] = "true" });
        using var client = api.CreateClient();

        await UseAllLoginAttemptsAsync(client, "198.51.100.1, 203.0.113.1");

        (await PostEmptyLoginAsync(client, "198.51.100.2, 203.0.113.1")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    // Without a proxy in front, anyone could send the header and get new attempts.
    [Fact]
    public async Task LoginLimit_WithoutTheProxySetting_ShouldIgnoreTheHeader()
    {
        await using var api = CreateApi([]);
        using var client = api.CreateClient();

        await UseAllLoginAttemptsAsync(client, "203.0.113.1");

        (await PostEmptyLoginAsync(client, "203.0.113.2")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private static async Task<HttpResponseMessage> PreflightAsync(HttpClient client, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,authorization,x-correlation-id");
        return await client.SendAsync(request, Ct);
    }

    private static string? AllowedOrigin(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;

    [Fact]
    public async Task Cors_ShouldLetInOnlyThePanel()
    {
        await using var api = CreateApi(new() { ["Cors:AllowedOrigins:0"] = Panel });
        using var client = api.CreateClient();

        var fromPanel = await PreflightAsync(client, Panel);
        var fromElsewhere = await PreflightAsync(client, "https://other.example");

        fromPanel.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        AllowedOrigin(fromPanel).ShouldBe(Panel);
        AllowedOrigin(fromElsewhere).ShouldBeNull();
    }

    // The panel shows the correlation id of an error and waits for Retry-After.
    [Fact]
    public async Task Cors_ShouldLetThePanelReadTheHeadersItUses()
    {
        await using var api = CreateApi(new() { ["Cors:AllowedOrigins:0"] = Panel });
        using var client = api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, RequestLogLevel.LivePath);
        request.Headers.Add("Origin", Panel);

        var response = await client.SendAsync(request, Ct);

        AllowedOrigin(response).ShouldBe(Panel);
        response.Headers.GetValues("Access-Control-Expose-Headers").Single().Split(',').Select(h => h.Trim())
            .ShouldBe(["X-Correlation-Id", "Retry-After", "X-Cache"], ignoreOrder: true);
    }

    [Fact]
    public async Task Cors_WithoutConfiguration_ShouldLetNobodyIn()
    {
        await using var api = CreateApi([]);
        using var client = api.CreateClient();

        AllowedOrigin(await PreflightAsync(client, Panel)).ShouldBeNull();
    }
}
