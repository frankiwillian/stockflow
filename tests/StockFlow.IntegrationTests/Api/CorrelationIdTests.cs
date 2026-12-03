using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Serilog.Events;
using StockFlow.Api.Observability;
using StockFlow.Domain.Users;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

public sealed class CorrelationIdTests(SqlServerFixture database) : IAsyncDisposable
{
    private readonly InMemoryLogSink _logs = new();
    private readonly ApiFactory _factory = new(database.ConnectionString, logSink: null);
    private ApiFactory? _loggingFactory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpRequestMessage Get(string path, string? correlationId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (correlationId is not null)
        {
            request.Headers.TryAddWithoutValidation(CorrelationId.HeaderName, correlationId);
        }

        return request;
    }

    private static string ResponseId(HttpResponseMessage response) =>
        response.Headers.GetValues(CorrelationId.HeaderName).ShouldHaveSingleItem();

    [Fact]
    public async Task Request_WithCorrelationIdHeader_ShouldEchoIt()
    {
        using var client = _factory.CreateClientAs(UserRole.Manager);

        var response = await client.SendAsync(Get("/api/products", "pedido-123.retry_1"), Ct);

        ResponseId(response).ShouldBe("pedido-123.retry_1");
    }

    [Fact]
    public async Task Request_WithoutHeader_ShouldGenerateId()
    {
        using var client = _factory.CreateClientAs(UserRole.Manager);

        var first = ResponseId(await client.SendAsync(Get("/api/products"), Ct));
        var second = ResponseId(await client.SendAsync(Get("/api/products"), Ct));

        CorrelationId.IsValid(first).ShouldBeTrue();
        first.ShouldNotBe(second);
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345")]
    public async Task Request_WithInvalidHeader_ShouldReplaceIt(string invalid)
    {
        using var client = _factory.CreateClientAs(UserRole.Manager);

        var id = ResponseId(await client.SendAsync(Get("/api/products", invalid), Ct));

        id.ShouldNotBe(invalid);
        CorrelationId.IsValid(id).ShouldBeTrue();
    }

    [Fact]
    public async Task ProblemDetails_ShouldIncludeCorrelationId()
    {
        using var client = _factory.CreateClientAs(UserRole.Manager);

        var response = await client.SendAsync(Get($"/api/products/{Guid.NewGuid()}", "erro-42"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!;
        problem.Extensions["correlationId"]!.ToString().ShouldBe("erro-42");
    }

    [Fact]
    public async Task ValidationProblem_ShouldCarryCodeAndCorrelationId()
    {
        using var client = _factory.CreateClientAs(UserRole.Manager);

        var response = await client.SendAsync(Get("/api/products?page=0", "validacao-7"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct))!;
        problem.Errors.Keys.ShouldBe(["Page"]);
        problem.Extensions["code"]!.ToString().ShouldBe("request.validation");
        problem.Extensions["correlationId"]!.ToString().ShouldBe("validacao-7");
    }

    [Fact]
    public async Task Logs_ShouldCarryCorrelationId()
    {
        _loggingFactory = new ApiFactory(database.ConnectionString, logSink: _logs);
        using var client = _loggingFactory.CreateClientAs(UserRole.Manager);

        await client.SendAsync(Get("/api/products", "log-check-7"), Ct);

        // The request completion line written by UseSerilogRequestLogging.
        var requestLog = _logs.Events.SingleOrDefault(e =>
            e.MessageTemplate.Text.StartsWith("HTTP", StringComparison.Ordinal)
            && e.Properties.TryGetValue("RequestPath", out var path)
            && path.ToString() == "\"/api/products\"");

        requestLog.ShouldNotBeNull();
        requestLog.Properties[CorrelationId.LogProperty].ShouldBe(new ScalarValue("log-check-7"));
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        if (_loggingFactory is not null)
        {
            await _loggingFactory.DisposeAsync();
        }
    }
}
