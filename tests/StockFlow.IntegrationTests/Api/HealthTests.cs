using System.Net;
using System.Text.Json.Nodes;
using StockFlow.IntegrationTests.Persistence;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;

namespace StockFlow.IntegrationTests.Api;

/// <summary>Redis and RabbitMQ (same images as docker-compose.yml), started only for the health tests.</summary>
public sealed class MessagingAndCacheFixture : IAsyncLifetime
{
    private readonly RedisContainer _redis = new RedisBuilder("redis:8-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-management").Build();

    public string RedisConnectionString => _redis.GetConnectionString();

    public string RabbitMqConnectionString => _rabbitMq.GetConnectionString();

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_redis.StartAsync(), _rabbitMq.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await _redis.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}

public sealed class HealthTests(SqlServerFixture database, MessagingAndCacheFixture services)
    : IClassFixture<MessagingAndCacheFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Non-routable address: packets are dropped, so a client waits until its own timeout.
    private const string BlackHole = "10.255.255.1";

    // Each check has 3 s; checks run in parallel. Generous margin for slow CI machines.
    private static readonly TimeSpan MaxHealthDuration = TimeSpan.FromSeconds(8);

    private async Task<(HttpStatusCode Status, JsonNode Body)> GetHealthAsync(
        Dictionary<string, string> settings,
        string? sqlConnectionString = null,
        string path = "/health/ready",
        string? environment = null)
    {
        // A broken SQL Server cannot run the startup migration, so that case uses a non-Development host.
        await using var factory = sqlConnectionString is null && environment is null
            ? new ApiFactory(database.ConnectionString, settings)
            : new ApiFactory(sqlConnectionString ?? database.ConnectionString, settings, environment: environment ?? "Testing");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, Ct);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        return (response.StatusCode, body);
    }

    private static TimeSpan Duration(JsonNode body) =>
        TimeSpan.FromMilliseconds(body["totalDurationMs"]!.GetValue<double>());

    private Dictionary<string, string> AllUp() => new()
    {
        ["ConnectionStrings:RabbitMQ"] = services.RabbitMqConnectionString,
        ["ConnectionStrings:Redis"] = services.RedisConnectionString,
    };

    private static string StatusOf(JsonNode body, string check) =>
        body["checks"]![check]!["status"]!.GetValue<string>();

    [Fact]
    public async Task Health_WithAllDependenciesUp_ShouldReturn200Healthy()
    {
        var (status, body) = await GetHealthAsync(AllUp());

        status.ShouldBe(HttpStatusCode.OK);
        body["status"]!.GetValue<string>().ShouldBe("Healthy");
        StatusOf(body, "sqlserver").ShouldBe("Healthy");
        StatusOf(body, "rabbitmq").ShouldBe("Healthy");
        StatusOf(body, "redis").ShouldBe("Healthy");
    }

    [Fact]
    public async Task Health_WithRedisDown_ShouldReturn200DegradedAndNameTheFailingCheck()
    {
        var settings = AllUp();
        settings["ConnectionStrings:Redis"] = "127.0.0.1:1"; // nothing listens there

        var (status, body) = await GetHealthAsync(settings);

        status.ShouldBe(HttpStatusCode.OK);
        body["status"]!.GetValue<string>().ShouldBe("Degraded");
        StatusOf(body, "redis").ShouldBe("Degraded");
        StatusOf(body, "sqlserver").ShouldBe("Healthy");
        StatusOf(body, "rabbitmq").ShouldBe("Healthy");
    }

    [Fact]
    public async Task Health_WithoutRabbitMqConfigured_ShouldReportNotConfigured()
    {
        var settings = AllUp();
        settings.Remove("ConnectionStrings:RabbitMQ");

        var (status, body) = await GetHealthAsync(settings);

        status.ShouldBe(HttpStatusCode.ServiceUnavailable);
        StatusOf(body, "rabbitmq").ShouldBe("Unhealthy");
        body["checks"]!["rabbitmq"]!["description"]!.GetValue<string>().ShouldContain("Not configured");
    }

    [Fact]
    public async Task Health_WithoutRedisConfigured_ShouldBeDegraded()
    {
        var settings = AllUp();
        settings.Remove("ConnectionStrings:Redis");

        var (status, body) = await GetHealthAsync(settings);

        status.ShouldBe(HttpStatusCode.OK);
        StatusOf(body, "redis").ShouldBe("Degraded");
        body["checks"]!["redis"]!["description"]!.GetValue<string>().ShouldContain("Not configured");
    }

    [Fact]
    public async Task Health_WithRedisNotResponding_ShouldAnswerWithinTimeout()
    {
        var settings = AllUp();
        settings["ConnectionStrings:Redis"] = $"{BlackHole}:6379";

        var (status, body) = await GetHealthAsync(settings);

        status.ShouldBe(HttpStatusCode.OK);
        StatusOf(body, "redis").ShouldBe("Degraded");
        Duration(body).ShouldBeLessThan(MaxHealthDuration);
    }

    [Fact]
    public async Task Health_WithSqlServerNotResponding_ShouldAnswerWithinTimeout()
    {
        var unreachable = $"Server={BlackHole},1433;Database=StockFlow;User Id=sa;Password=x;TrustServerCertificate=True;Connect Timeout=30";

        // The host is not Development, so the detail is turned on by its setting.
        var settings = AllUp();
        settings["Health:ShowDetails"] = "true";

        var (status, body) = await GetHealthAsync(settings, unreachable);

        status.ShouldBe(HttpStatusCode.ServiceUnavailable);
        StatusOf(body, "sqlserver").ShouldBe("Unhealthy");
        StatusOf(body, "redis").ShouldBe("Healthy");
        Duration(body).ShouldBeLessThan(MaxHealthDuration);
    }

    // The container platform restarts a process that is not live: it must not depend on the database.
    [Fact]
    public async Task Live_WithSqlServerNotResponding_ShouldAnswer200AtOnce()
    {
        var unreachable = $"Server={BlackHole},1433;Database=StockFlow;User Id=sa;Password=x;TrustServerCertificate=True;Connect Timeout=30";

        var (status, body) = await GetHealthAsync(AllUp(), unreachable, "/health/live");

        status.ShouldBe(HttpStatusCode.OK);
        body["status"]!.GetValue<string>().ShouldBe("Healthy");
        body["checks"]!.AsObject().ShouldBeEmpty();
        Duration(body).ShouldBeLessThan(TimeSpan.FromSeconds(1));
    }

    // Outside the developer's machine anyone may call it: a staging or public demonstration too.
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Ready_OutsideDevelopment_ShouldSayOnlyTheStatus(string environment)
    {
        var settings = AllUp();
        settings["ConnectionStrings:Redis"] = "127.0.0.1:1";
        settings["Jwt:Key"] = "only-for-tests-only-for-tests-only-for-tests";

        var (status, body) = await GetHealthAsync(settings, environment: environment);

        status.ShouldBe(HttpStatusCode.OK);
        body.AsObject().Select(property => property.Key).ShouldBe(["status"]);
        body["status"]!.GetValue<string>().ShouldBe("Degraded");
    }

    [Fact]
    public async Task OldHealthPath_ShouldNotExist()
    {
        await using var factory = new ApiFactory(database.ConnectionString, AllUp());
        using var client = factory.CreateClient();

        // Like any unknown path, it asks for a login.
        (await client.GetAsync("/health", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Health_WithFailingCheck_ShouldNotExposeExceptionDetails()
    {
        var settings = AllUp();
        settings["ConnectionStrings:Redis"] = "127.0.0.1:1";

        var (_, body) = await GetHealthAsync(settings);

        body["checks"]!["redis"]!["description"]!.GetValue<string>().ShouldBe("Cannot connect to Redis. The queries go to the database.");
    }
}
