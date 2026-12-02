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

    private async Task<(HttpStatusCode Status, JsonNode Body)> GetHealthAsync(Dictionary<string, string> settings)
    {
        await using var factory = new ApiFactory(database.ConnectionString, settings);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", Ct);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!;
        return (response.StatusCode, body);
    }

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
    public async Task Health_WithRedisDown_ShouldReturn503AndNameTheFailingCheck()
    {
        var settings = AllUp();
        settings["ConnectionStrings:Redis"] = "127.0.0.1:1"; // nothing listens there

        var (status, body) = await GetHealthAsync(settings);

        status.ShouldBe(HttpStatusCode.ServiceUnavailable);
        body["status"]!.GetValue<string>().ShouldBe("Unhealthy");
        StatusOf(body, "redis").ShouldBe("Unhealthy");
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
}
