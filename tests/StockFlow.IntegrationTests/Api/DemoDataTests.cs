using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Auth;
using StockFlow.Api.Demo;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Reports;
using StockFlow.Application.Sales;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Users;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>What people find when they open the system for the first time. Each test needs a database of its own.</summary>
public class DemoDataTests(SqlServerFixture server) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly IsolatedDatabaseFixture database = new(server);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => database.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        await database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private ApiFactory CreateApi(string enabled = "true", string environment = "Development") =>
        new(database.ConnectionString, new Dictionary<string, string> { [DemoData.EnabledKey] = enabled }, environment: environment);

    private static async Task<T> GetAsync<T>(HttpClient client, string path) => (await client.GetFromJsonAsync<T>(path, Json, Ct))!;

    private async Task<(int Products, int Movements, int Orders, int Suggestions)> CountAsync(Guid? companyId = null)
    {
        await using var context = database.CreateContext(companyId);
        return (
            await context.Products.CountAsync(Ct),
            await context.StockMovements.CountAsync(Ct),
            await context.SalesOrders.CountAsync(Ct),
            await context.PurchaseSuggestions.CountAsync(Ct));
    }

    // The README quotes these numbers.
    [Fact]
    public async Task Load_ShouldShowEverySituationOnTheScreens()
    {
        await using var api = CreateApi();
        using var client = api.CreateClientAs(UserRole.Manager);

        var stock = await GetAsync<StockReportResponse>(client, "/api/reports/stock");
        (stock.ProductCount, stock.StockoutCount, stock.AttentionCount).ShouldBe((50, 7, 5));
        stock.StockValue.ShouldBeGreaterThan(0);

        var curve = await GetAsync<AbcReportResponse>(client, "/api/reports/abc");
        curve.Classes.Select(c => (c.Class, c.ProductCount)).ShouldBe([(AbcClass.A, 13), (AbcClass.B, 17), (AbcClass.C, 20)]);

        var replenishment = await GetAsync<PagedResult<ReplenishmentResponse>>(client, "/api/replenishment?pageSize=100");
        replenishment.Items.Select(p => p.Status).Distinct().ShouldBe(Enum.GetValues<ReplenishmentStatus>(), ignoreOrder: true);
        replenishment.Items.Select(p => p.DemandSource).Distinct().ShouldBe(Enum.GetValues<DemandSource>(), ignoreOrder: true);
        replenishment.Items.ShouldAllBe(p => p.AbcClass != null);

        foreach (var (status, count) in new[]
        {
            (SalesOrderStatus.Shipped, 694), (SalesOrderStatus.Cancelled, 24), (SalesOrderStatus.Reserved, 4), (SalesOrderStatus.AwaitingStock, 2),
        })
        {
            (await GetAsync<PagedResult<SalesOrderSummaryResponse>>(client, $"/api/sales-orders?status={status}")).TotalCount.ShouldBe(count, $"{status}");
        }

        foreach (var (status, count) in new[]
        {
            (PurchaseSuggestionStatus.Open, 7), (PurchaseSuggestionStatus.Approved, 164), (PurchaseSuggestionStatus.Rejected, 1),
        })
        {
            (await GetAsync<PagedResult<PurchaseSuggestionResponse>>(client, $"/api/purchase-suggestions?status={status}"))
                .TotalCount.ShouldBe(count, $"{status}");
        }
    }

    [Fact]
    public async Task Load_ShouldHappenOnceAndOnlyInTheFirstCompany()
    {
        await using (var first = CreateApi())
        {
            using var client = first.CreateClient();
        }

        var loaded = await CountAsync();
        loaded.Products.ShouldBe(50);

        await using var second = CreateApi();
        using var again = second.CreateClient();

        (await CountAsync()).ShouldBe(loaded);
        (await CountAsync(TestCompanies.Second)).ShouldBe((0, 0, 0, 0));
    }

    [Fact]
    public async Task Load_ByTwoInstancesAtTheSameTime_ShouldHappenOnce()
    {
        await using var first = CreateApi();
        await using var second = CreateApi();

        await Task.WhenAll(Task.Run(() => first.CreateClient().Dispose(), Ct), Task.Run(() => second.CreateClient().Dispose(), Ct));

        var loaded = await CountAsync();
        (loaded.Products, loaded.Orders).ShouldBe((50, 724));
    }

    [Fact]
    public async Task Load_ShouldLeaveNothingForTheWorkerToDo()
    {
        await using var api = CreateApi();
        using var client = api.CreateClient();

        await using var context = database.CreateContext();
        (await context.OutboxMessages.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Load_ShouldLetTheNextOrderContinueTheNumbers()
    {
        await using var api = CreateApi();
        using var client = api.CreateClientAs(UserRole.Manager);
        var product = (await GetAsync<PagedResult<ProductResponse>>(client, "/api/products?pageSize=1")).Items[0];

        var response = await client.PostAsJsonAsync(
            "/api/sales-orders", new { customerName = "Loja Centro", items = new[] { new { productId = product.Id, quantity = 1 } } }, Json, Ct);

        (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!.DocumentNumber.ShouldBe("SO-000725");
    }

    [Fact]
    public async Task Load_WithAnyProductAlready_ShouldChangeNothing()
    {
        await using (var context = database.CreateContext())
        {
            context.Products.Add(Product.Create(Sku.Create("REAL-001"), "Produto de verdade", 1m, 1));
            await context.SaveChangesAsync(Ct);
        }

        await using var api = CreateApi();
        using var client = api.CreateClient();

        (await CountAsync()).ShouldBe((1, 0, 0, 0));
    }

    [Fact]
    public async Task TurnedOff_ShouldLoadNothing()
    {
        await using var api = CreateApi(enabled: "false");
        using var client = api.CreateClient();

        (await CountAsync()).ShouldBe((0, 0, 0, 0));
    }

    // The public demonstration: a fresh database gets the tables, the test users and the made-up company.
    [Fact]
    public async Task Demo_ShouldOpenWithTheTestUsersAndTheData()
    {
        await using var api = CreateApi(environment: "Demo");
        using var client = api.CreateClient();

        var login = await client.PostAsJsonAsync("/api/auth/login", new { userName = "gestor", password = InitialUsers.TestPassword }, Ct);
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>(Json, Ct)).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        (await GetAsync<StockReportResponse>(client, "/api/reports/stock")).ProductCount.ShouldBe(50);
        (await client.GetAsync("/openapi/v1.json", Ct)).StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task OutsideDevelopment_ShouldNotStart()
    {
        await using var api = CreateApi(environment: "Production");

        Should.Throw<InvalidOperationException>(() => api.CreateClient()).Message.ShouldContain(DemoData.EnabledKey);
        (await CountAsync()).ShouldBe((0, 0, 0, 0));
    }
}
