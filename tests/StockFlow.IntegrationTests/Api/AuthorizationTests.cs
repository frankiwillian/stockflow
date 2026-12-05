using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Domain.Users;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>Who can call each endpoint. The table is the one the Product Owner approved (docs/produto/visao.md).</summary>
public class AuthorizationTests(SqlServerFixture database) : ApiTestBase(database)
{
    private const UserRole O = UserRole.Operator;
    private const UserRole B = UserRole.Buyer;
    private const UserRole M = UserRole.Manager;

    private static readonly (string Method, string Route, UserRole[] Allowed)[] Table =
    [
        ("POST", "/api/auth/logout", [O, B, M]),
        ("GET", "/api/products", [O, B, M]),
        ("GET", "/api/products/{id}", [O, B, M]),
        ("POST", "/api/products", [B, M]),
        ("PUT", "/api/products/{id}", [B, M]),
        ("DELETE", "/api/products/{id}", [B, M]),
        ("GET", "/api/products/{productId}/stock", [O, B, M]),
        ("GET", "/api/products/{productId}/stock/movements", [O, B, M]),
        ("POST", "/api/products/{productId}/stock/movements", [O, M]),
        ("GET", "/api/sales-orders", [O, B, M]),
        ("GET", "/api/sales-orders/{id}", [O, B, M]),
        ("POST", "/api/sales-orders", [O, M]),
        ("POST", "/api/sales-orders/{id}/ship", [O, M]),
        ("POST", "/api/sales-orders/{id}/cancel", [O, M]),
        ("POST", "/api/sales-orders/{id}/reserve", [O, M]),
        ("GET", "/api/replenishment", [B, M]),
        ("GET", "/api/purchase-suggestions", [B, M]),
        ("POST", "/api/purchase-suggestions/{id}/approve", [B, M]),
        ("POST", "/api/purchase-suggestions/{id}/reject", [B, M]),
        ("GET", "/api/reports/abc", [M]),
        ("GET", "/api/reports/stock", [M]),
    ];

    private static readonly string[] OpenOnPurpose =
        ["GET /", "GET /openapi/{documentName}.json", "POST /api/auth/login", "POST /api/auth/refresh", "/health/live", "GET /health/ready"];

    // It has a password of its own, so no role opens it (JobsDashboardTests).
    private static readonly string[] ForTheOperation = ["/jobs/{**path}"];

    public static TheoryData<string, string> Endpoints => [.. Table.Select(row => (row.Method, row.Route))];

    private static async Task<HttpResponseMessage> CallAsync(HttpClient client, string method, string route)
    {
        // An id that does not exist: who is allowed gets past the authorization and finds nothing.
        var path = route.Replace("{id}", Guid.NewGuid().ToString(), StringComparison.Ordinal)
            .Replace("{productId}", Guid.NewGuid().ToString(), StringComparison.Ordinal);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request, Ct);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_WithoutLogin_ShouldReturn401(string method, string route)
    {
        using var client = CreateAnonymousClient();

        var response = await CallAsync(client, method, route);

        response.Headers.WwwAuthenticate.ShouldHaveSingleItem().Scheme.ShouldBe("Bearer");
        CodeOf(await ReadProblemAsync(response, HttpStatusCode.Unauthorized)).ShouldBe("auth.unauthenticated");
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_ShouldAnswerOnlyTheRolesOfTheTable(string method, string route)
    {
        var allowed = Table.Single(row => row.Method == method && row.Route == route).Allowed;

        foreach (var role in Enum.GetValues<UserRole>())
        {
            using var client = CreateClientAs(role);

            var response = await CallAsync(client, method, route);

            if (allowed.Contains(role))
            {
                response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized, $"{role}");
                response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden, $"{role}");
                ((int)response.StatusCode).ShouldBeLessThan(500, $"{role}");
            }
            else
            {
                response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{role}");
                CodeOf(await ReadProblemAsync(response, HttpStatusCode.Forbidden)).ShouldBe("auth.forbidden");
            }
        }
    }

    [Fact]
    public void EveryEndpoint_ShouldHaveAPolicyOrBeOpenOnPurpose()
    {
        var endpoints = Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => (
                Names: NamesOf(endpoint).ToList(),
                IsOpen: endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null,
                HasPolicy: endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy is not null)))
            .ToList();

        endpoints.Where(e => e.IsOpen).SelectMany(e => e.Names).ShouldBe(OpenOnPurpose, ignoreOrder: true);
        endpoints.Where(e => !e.IsOpen && !e.HasPolicy).SelectMany(e => e.Names).ShouldBeEmpty();

        // A new endpoint has to enter the table, so someone decides who can call it.
        endpoints.Where(e => !e.IsOpen).SelectMany(e => e.Names)
            .ShouldBe(Table.Select(row => $"{row.Method} {row.Route}").Concat(ForTheOperation), ignoreOrder: true);
    }

    [Fact]
    public async Task UnknownRoute_WithoutLogin_ShouldReturn401AndNotTellWhatExists()
    {
        using var client = CreateAnonymousClient();

        (await client.GetAsync("/api/nothing-here", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Client.GetAsync("/api/nothing-here", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static IEnumerable<string> NamesOf(RouteEndpoint endpoint)
    {
        var route = "/" + endpoint.RoutePattern.RawText!.Trim('/').Replace(":guid", string.Empty, StringComparison.Ordinal);
        var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [];
        return methods.Count == 0 ? [route] : methods.Select(method => $"{method} {route}");
    }
}
