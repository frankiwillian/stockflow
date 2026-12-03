using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using StockFlow.Application.Products;
using StockFlow.Domain.Users;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>Runs the real Api (Development) against the Testcontainers SQL Server.</summary>
/// <param name="connectionString">SQL Server connection string.</param>
/// <param name="settings">Extra configuration, such as the RabbitMQ and Redis connection strings.</param>
/// <param name="logSink">Optional sink that receives every Serilog event, for log assertions.</param>
/// <param name="environment">Host environment; Development also applies migrations on startup.</param>
public sealed class ApiFactory(
    string connectionString,
    IReadOnlyDictionary<string, string>? settings = null,
    ILogEventSink? logSink = null,
    string environment = "Development") : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);

        // SQL command logs (Information in Development) would flood the test output.
        builder.UseSetting("Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore.Database.Command", "Warning");
        builder.UseSetting("ConnectionStrings:SqlServer", connectionString);
        // The user-secrets of the developer are loaded in Development, and their Redis would mix the databases of the tests.
        builder.UseSetting("ConnectionStrings:Redis", "");
        builder.UseSetting("Jwt:Key", "only-for-tests-only-for-tests-only-for-tests");

        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        if (logSink is not null)
        {
            // Program reads sinks from DI (ReadFrom.Services).
            builder.ConfigureServices(services => services.AddSingleton(logSink));
        }
    }
}

/// <summary>Keeps Serilog events in memory so tests can inspect their properties.</summary>
public sealed class InMemoryLogSink : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public IReadOnlyCollection<LogEvent> Events => _events;

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);
}

public abstract class ApiTestBase(string connectionString) : IAsyncDisposable
{
    /// <summary>For most tests: they share one database, so each one uses its own data.</summary>
    protected ApiTestBase(SqlServerFixture database) : this(database.ConnectionString)
    {
    }

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly ApiFactory _factory = new(connectionString);
    private HttpClient? _client;

    /// <summary>Enters as the manager, who can call everything.</summary>
    protected HttpClient Client => _client ??= _factory.CreateClientAs(UserRole.Manager);

    protected HttpClient CreateClientAs(UserRole role, Guid? companyId = null) => _factory.CreateClientAs(role, companyId);

    protected HttpClient CreateAnonymousClient() => _factory.CreateClient();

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
