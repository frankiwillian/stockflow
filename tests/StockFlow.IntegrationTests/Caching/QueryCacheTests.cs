using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Products;
using StockFlow.Application.Reports;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Caching;
using StockFlow.IntegrationTests.Api;
using StockFlow.IntegrationTests.Persistence;
using Testcontainers.Redis;

namespace StockFlow.IntegrationTests.Caching;

public sealed class RedisFixture : IAsyncLifetime
{
    public RedisContainer Container { get; } = new RedisBuilder("redis:8-alpine").Build();

    public async ValueTask InitializeAsync() => await Container.StartAsync();

    public ValueTask DisposeAsync() => Container.DisposeAsync();
}

/// <summary>The real Api with a real Redis. Each test has its own database, because a list covers all of it.</summary>
public sealed class QueryCacheTests(SqlServerFixture server, RedisFixture redis) : IClassFixture<RedisFixture>, IAsyncLifetime
{
    private const string Catalog = "/api/products";
    private const string Abc = "/api/reports/abc";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly IsolatedDatabaseFixture _database = new(server);
    private ApiFactory _factory = null!;
    private HttpClient _manager = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();

        // The companies have the same ids in every test, so what the others left is in the way.
        await using (var connection = await ConnectionMultiplexer.ConnectAsync(redis.Container.GetConnectionString() + ",allowAdmin=true"))
        {
            await connection.GetServers()[0].FlushDatabaseAsync();
        }

        _factory = CreateApi(redis.Container.GetConnectionString());
        await ConnectAsync(_factory);
        _manager = _factory.CreateClientAs(UserRole.Manager);
    }

    public async ValueTask DisposeAsync()
    {
        _manager.Dispose();
        await _factory.DisposeAsync();
    }

    private ApiFactory CreateApi(string redisConnectionString) => new(
        _database.ConnectionString, new Dictionary<string, string> { ["ConnectionStrings:Redis"] = redisConnectionString });

    // A slow first connection would start the pause, and the test would find no cache.
    private static async Task ConnectAsync(ApiFactory factory)
    {
        var database = await factory.Services.GetRequiredService<RedisConnection>().GetDatabaseAsync(TimeSpan.FromSeconds(30), Ct);
        await database.PingAsync();
    }

    private static async Task<(string? Cache, T Body)> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cache = response.Headers.TryGetValues("X-Cache", out var values) ? values.Single() : null;
        return (cache, (await response.Content.ReadFromJsonAsync<T>(Json, Ct))!);
    }

    private static async Task<string?> CacheOfAsync(HttpClient client, string url) => (await GetAsync<object>(client, url)).Cache;

    private static async Task<TResponse> PostAsync<TResponse>(HttpClient client, string url, object? body)
    {
        using var response = await client.PostAsJsonAsync(url, body, Json, Ct);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<TResponse>(Json, Ct))!;
    }

    private static Task<ProductResponse> CreateProductAsync(HttpClient client, string sku = "P-001") => PostAsync<ProductResponse>(
        client, Catalog, new CreateProductRequest { Sku = sku, Name = "Parafuso", UnitCost = 2m, LeadTimeDays = 7 });

    private static UpdateProductRequest Rename(string name) => new() { Name = name, UnitCost = 2m, LeadTimeDays = 7 };

    private static async Task FillAsync(HttpClient client)
    {
        await CacheOfAsync(client, Catalog);
        await CacheOfAsync(client, Abc);
        (await CacheOfAsync(client, Catalog)).ShouldBe("HIT");
        (await CacheOfAsync(client, Abc)).ShouldBe("HIT");
    }

    private async Task WaitForTheCacheAsync()
    {
        for (var deadline = DateTime.UtcNow.AddSeconds(30); await CacheOfAsync(_manager, Catalog) != "HIT";)
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue("The cache was not used again.");
            await Task.Delay(500, Ct);
        }
    }

    [Fact]
    public async Task SecondRead_ShouldComeFromTheCacheWithTheSameAnswer()
    {
        await CreateProductAsync(_manager);

        var first = await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog);
        var firstCurve = await GetAsync<AbcReportResponse>(_manager, Abc);

        // Behind the back of the system, so only the database knows.
        await using (var context = _database.CreateContext())
        {
            await context.Products.ExecuteUpdateAsync(update => update.SetProperty(p => p.Name, "Outro"), Ct);
        }

        var second = await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog);
        var secondCurve = await GetAsync<AbcReportResponse>(_manager, Abc);

        (first.Cache, firstCurve.Cache, second.Cache, secondCurve.Cache).ShouldBe(("MISS", "MISS", "HIT", "HIT"));
        second.Body.ShouldBeEquivalentTo(first.Body);
        secondCurve.Body.ShouldBeEquivalentTo(firstCurve.Body);
        (await CacheOfAsync(_manager, $"{Catalog}?page=2")).ShouldBe("MISS");
        (await GetAsync<PagedResult<ProductResponse>>(_manager, $"{Catalog}?search=Outro")).Body.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task ChangesOfProducts_ShouldInvalidateTheCatalogAndTheCurve()
    {
        await FillAsync(_manager);
        var product = await CreateProductAsync(_manager);
        (await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog)).Body.TotalCount.ShouldBe(1);
        (await GetAsync<AbcReportResponse>(_manager, Abc)).Body.Products.TotalCount.ShouldBe(1);

        await FillAsync(_manager);
        (await _manager.PutAsJsonAsync($"{Catalog}/{product.Id}", Rename("Porca"), Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog)).Body.Items.Single().Name.ShouldBe("Porca");
        (await GetAsync<AbcReportResponse>(_manager, Abc)).Body.Products.Items.Single().Name.ShouldBe("Porca");

        await FillAsync(_manager);
        (await _manager.DeleteAsync($"{Catalog}/{product.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog)).Body.TotalCount.ShouldBe(0);
        (await GetAsync<AbcReportResponse>(_manager, Abc)).Body.Products.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Shipment_ShouldInvalidateOnlyTheCurve()
    {
        var product = await CreateProductAsync(_manager);
        await PostAsync<object>(
            _manager, $"{Catalog}/{product.Id}/stock/movements", new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = 10 });
        var order = await PostAsync<SalesOrderResponse>(_manager, "/api/sales-orders", new CreateSalesOrderRequest
        {
            CustomerName = "Loja Centro",
            Items = [new SalesOrderLine { ProductId = product.Id, Quantity = 4 }],
        });
        await PostAsync<object>(_manager, $"/api/sales-orders/{order.Id}/reserve", null);
        await FillAsync(_manager);

        await PostAsync<object>(_manager, $"/api/sales-orders/{order.Id}/ship", null);

        (await GetAsync<AbcReportResponse>(_manager, Abc)).ShouldSatisfyAllConditions(
            curve => curve.Cache.ShouldBe("MISS"), curve => curve.Body.ConsumptionValue.ShouldBe(8m));
        (await CacheOfAsync(_manager, Catalog)).ShouldBe("HIT");
    }

    [Fact]
    public async Task RefusedChange_ShouldNotInvalidate()
    {
        await FillAsync(_manager);

        using var refused = await _manager.PutAsJsonAsync($"{Catalog}/{Guid.NewGuid()}", Rename("Porca"), Json, Ct);

        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CacheOfAsync(_manager, Catalog)).ShouldBe("HIT");
    }

    [Fact]
    public async Task AnswerReadBeforeAnInvalidation_ShouldNotComeBack()
    {
        await using var scope = _factory.Services.CreateCompanyScope();
        var cache = scope.ServiceProvider.GetRequiredService<IQueryCache>();
        var reading = await cache.FindAsync<string>(CacheGroups.Catalog, "key", Ct);

        await cache.InvalidateAsync([CacheGroups.Catalog]);
        await cache.StoreAsync(reading.Slot.ShouldNotBeNull(), "old", Ct);

        (await cache.FindAsync<string>(CacheGroups.Catalog, "key", Ct)).IsHit.ShouldBeFalse();
    }

    [Fact]
    public async Task UnreadableAnswer_ShouldBeReplaced()
    {
        await using var scope = _factory.Services.CreateCompanyScope();
        var cache = scope.ServiceProvider.GetRequiredService<IQueryCache>();
        var slot = (await cache.FindAsync<int>(CacheGroups.Catalog, "key", Ct)).Slot.ShouldNotBeNull();
        await cache.StoreAsync(slot, "not a number", Ct);

        (await cache.FindAsync<int>(CacheGroups.Catalog, "key", Ct)).ShouldBe(new CacheLookup<int>(false, 0, slot));

        await cache.StoreAsync(slot, 7, Ct);
        (await cache.FindAsync<int>(CacheGroups.Catalog, "key", Ct)).Value.ShouldBe(7);
    }

    [Fact]
    public async Task Companies_ShouldNotShareAnswersNorInvalidations()
    {
        using var other = _factory.CreateClientAs(UserRole.Manager, TestCompanies.Second);
        await CreateProductAsync(_manager);
        await FillAsync(_manager);

        var catalog = await GetAsync<PagedResult<ProductResponse>>(other, Catalog);
        var curve = await GetAsync<AbcReportResponse>(other, Abc);
        (catalog.Cache, catalog.Body.TotalCount, curve.Cache, curve.Body.Products.TotalCount).ShouldBe(("MISS", 0, "MISS", 0));

        await CreateProductAsync(other, "P-002");
        (await CacheOfAsync(_manager, Catalog)).ShouldBe("HIT");
    }

    [Fact]
    public async Task ChangeInOneApi_ShouldBeSeenInAnother()
    {
        await using var second = CreateApi(redis.Container.GetConnectionString());
        await ConnectAsync(second);
        using var other = second.CreateClientAs(UserRole.Manager);
        await FillAsync(_manager);
        (await CacheOfAsync(other, Catalog)).ShouldBe("HIT");

        await CreateProductAsync(other);

        (await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog)).Body.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Cache_ShouldNotLetInWhoTheEndpointRefuses()
    {
        await FillAsync(_manager);
        using var operatorClient = _factory.CreateClientAs(UserRole.Operator);

        (await operatorClient.GetAsync(Abc, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Keys_ShouldExpire()
    {
        await FillAsync(_manager);

        await using var connection = await ConnectionMultiplexer.ConnectAsync(redis.Container.GetConnectionString());
        var database = connection.GetDatabase();
        var keys = connection.GetServers()[0].Keys(pattern: "stockflow:*").ToList();

        keys.Count.ShouldBe(4); // a version and an answer of each group
        foreach (var key in keys)
        {
            var lifetime = (await database.KeyTimeToLiveAsync(key)).ShouldNotBeNull($"{key}");
            lifetime.ShouldBeLessThanOrEqualTo(key.ToString().EndsWith(":version", StringComparison.Ordinal) ? TimeSpan.FromDays(1) : TimeSpan.FromMinutes(10));
        }
    }

    [Theory]
    [InlineData("")] // not configured
    [InlineData("127.0.0.1:1")] // nothing listens there
    [InlineData("10.255.255.1:6379")] // does not answer
    [InlineData("127.0.0.1:1,notAnOption=x")]
    public async Task WithoutRedis_ShouldReadAndWriteInTheDatabase(string connectionString)
    {
        await using var factory = CreateApi(connectionString);
        using var client = factory.CreateClientAs(UserRole.Manager);
        await client.GetAsync("/api/purchase-suggestions", Ct); // warms up, so the time below is of the cache
        var started = Stopwatch.GetTimestamp();

        (await CacheOfAsync(client, Catalog)).ShouldBe("MISS");
        await CreateProductAsync(client);
        (await GetAsync<PagedResult<ProductResponse>>(client, Catalog)).ShouldSatisfyAllConditions(
            catalog => catalog.Cache.ShouldBe("MISS"), catalog => catalog.Body.TotalCount.ShouldBe(1));

        Stopwatch.GetElapsedTime(started).ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task RedisThatStopsAnswering_ShouldNotStopTheSystemAndShouldBeUsedAgainWhenItIsBack()
    {
        await FillAsync(_manager);
        await using var scope = _factory.Services.CreateCompanyScope();
        var cache = scope.ServiceProvider.GetRequiredService<IQueryCache>();
        await redis.Container.PauseAsync(Ct);
        try
        {
            // The first one waits for the limit of a command, and the next ones do not wait.
            var started = Stopwatch.GetTimestamp();
            (await cache.FindAsync<string>(CacheGroups.Catalog, "key", Ct)).Slot.ShouldBeNull();
            Stopwatch.GetElapsedTime(started).ShouldBeLessThan(TimeSpan.FromMilliseconds(900));

            started = Stopwatch.GetTimestamp();
            (await cache.FindAsync<string>(CacheGroups.Catalog, "key", Ct)).Slot.ShouldBeNull();
            Stopwatch.GetElapsedTime(started).ShouldBeLessThan(TimeSpan.FromMilliseconds(300));

            (await CacheOfAsync(_manager, Catalog)).ShouldBe("MISS");
        }
        finally
        {
            await redis.Container.UnpauseAsync(Ct);
        }

        await WaitForTheCacheAsync();
    }

    [Fact]
    public async Task InvalidationThatFailed_ShouldHappenBeforeTheCacheIsUsedAgain()
    {
        var product = await CreateProductAsync(_manager);
        await FillAsync(_manager);
        await using var connection = await ConnectionMultiplexer.ConnectAsync(redis.Container.GetConnectionString() + ",allowAdmin=true");
        var database = connection.GetDatabase();

        // Redis answers the queries and refuses only the command that invalidates.
        await database.ExecuteAsync("ACL", "SETUSER", "default", "-del", "-unlink");
        try
        {
            (await _manager.PutAsJsonAsync($"{Catalog}/{product.Id}", Rename("Porca"), Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog)).Body.Items.Single().Name.ShouldBe("Porca");
        }
        finally
        {
            await database.ExecuteAsync("ACL", "SETUSER", "default", "+del", "+unlink");
        }

        await WaitForTheCacheAsync();
        (await GetAsync<PagedResult<ProductResponse>>(_manager, Catalog)).Body.Items.Single().Name.ShouldBe("Porca");
        (await GetAsync<AbcReportResponse>(_manager, Abc)).Body.Products.Items.Single().Name.ShouldBe("Porca");
    }

    [Fact]
    public async Task EndpointWithoutCache_ShouldNotHaveTheHeader() =>
        (await CacheOfAsync(_manager, "/api/replenishment")).ShouldBeNull();
}
