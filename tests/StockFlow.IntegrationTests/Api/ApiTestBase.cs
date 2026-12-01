using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using StockFlow.Application.Products;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>Runs the real Api (Development) against the Testcontainers SQL Server.</summary>
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:SqlServer", connectionString);
    }
}

public abstract class ApiTestBase(SqlServerFixture database) : IAsyncDisposable
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly ApiFactory _factory = new(database.ConnectionString);
    private HttpClient? _client;

    protected HttpClient Client => _client ??= _factory.CreateClient();

    /// <summary>The Api's DI container, for tests that drive the Application layer directly.</summary>
    protected IServiceProvider Services => _factory.Services;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected static string UniqueSku() => $"API-{Guid.NewGuid():N}"[..16].ToUpperInvariant();

    protected static CreateProductRequest NewProduct(string? sku = null, string name = "Parafuso sextavado M8") => new()
    {
        Sku = sku ?? UniqueSku(),
        Name = name,
        UnitCost = 1.25m,
        LeadTimeDays = 7,
    };

    protected async Task<ProductResponse> CreateProductAsync(CreateProductRequest? request = null)
    {
        var response = await Client.PostAsJsonAsync("/api/products", request ?? NewProduct(), Json, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ProductResponse>(Json, Ct))!;
    }

    protected static async Task<ProblemDetails> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>(Json, Ct))!;
    }

    protected static string? CodeOf(ProblemDetails problem) =>
        problem.Extensions.TryGetValue("code", out var code) ? code?.ToString() : null;

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _factory.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
