using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>A manager, who can call everything, only reaches the data of their own company.</summary>
// A database of its own, because the lists cover all of it.
public class TenantIsolationTests(IsolatedDatabaseFixture database)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>
{
    private sealed record Data(ProductResponse Product, Guid OrderId, Guid SuggestionId);

    /// <summary>The endpoints of the authorization table that take an id, so a new one enters here by itself.</summary>
    public static TheoryData<string, string> EndpointsWithId =>
        [.. AuthorizationTests.Endpoints.Select(row => row.Data).Where(row => row.Item2.Contains('{', StringComparison.Ordinal))];

    /// <summary>
    /// The lists of the same table. A new one fails here until this test knows how to call it.
    /// The stock report only has totals, so it has a test of its own (StockReportEndpointsTests).
    /// </summary>
    public static TheoryData<string> Lists =>
        [.. AuthorizationTests.Endpoints.Select(row => row.Data).Where(row => row is ("GET", not "/api/reports/stock" and var route) && !route.Contains('{', StringComparison.Ordinal)).Select(row => row.Item2)];

    private HttpClient OfSecondCompany() => CreateClientAs(UserRole.Manager, TestCompanies.Second);

    /// <summary>One of each, in the first company: 7 units on hand, a sale of 3, an order of 3 and an open suggestion.</summary>
    private async Task<Data> GivenDataOfTheFirstCompanyAsync()
    {
        var product = await CreateProductAsync();
        (await Client.PostAsJsonAsync(
            $"/api/products/{product.Id}/stock/movements", new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = 10 }, Json, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        var sale = await OrderAsync(product.Id);
        (await Client.PostAsync($"/api/sales-orders/{sale}/reserve", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Client.PostAsync($"/api/sales-orders/{sale}/ship", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var order = await OrderAsync(product.Id);
        var suggestion = PurchaseSuggestion.Create(product.Id, 276, 10, 110, DateTimeOffset.UtcNow);
        await using var context = database.CreateContext();
        context.PurchaseSuggestions.Add(suggestion);
        await context.SaveChangesAsync(Ct);
        return new Data(product, order, suggestion.Id);
    }

    private async Task<Guid> OrderAsync(Guid productId)
    {
        var response = await Client.PostAsJsonAsync("/api/sales-orders", NewOrder(productId), Json, Ct);
        return (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!.Id;
    }

    private static CreateSalesOrderRequest NewOrder(Guid productId) => new()
    {
        CustomerName = "Loja",
        Items = [new SalesOrderLine { ProductId = productId, Quantity = 3 }],
    };

    private static Task<HttpResponseMessage> CallAsync(HttpClient client, string method, string route, Data data)
    {
        var id = route.StartsWith("/api/products/", StringComparison.Ordinal) ? data.Product.Id
            : route.StartsWith("/api/sales-orders/", StringComparison.Ordinal) ? data.OrderId
            : route.StartsWith("/api/purchase-suggestions/", StringComparison.Ordinal) ? data.SuggestionId
            : throw new InvalidOperationException($"Tell this test which id goes in '{route}'.");
        var path = route.Replace("{id}", id.ToString(), StringComparison.Ordinal).Replace("{productId}", id.ToString(), StringComparison.Ordinal);

        // Valid, so only the owner can be the reason of a refusal.
        object? body = (method, route) switch
        {
            ("PUT", _) => new { name = "Outro nome", unitCost = 9m, leadTimeDays = 1 },
            ("POST", _) when route.EndsWith("/movements", StringComparison.Ordinal) =>
                new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = 5 },
            _ => null,
        };
        var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = body is null ? null : JsonContent.Create(body, options: Json) };
        return client.SendAsync(request, Ct);
    }

    private async Task<string> SnapshotAsync(Data data)
    {
        string[] paths =
        [
            $"/api/products/{data.Product.Id}", $"/api/products/{data.Product.Id}/stock", $"/api/products/{data.Product.Id}/stock/movements",
            $"/api/sales-orders/{data.OrderId}",
        ];
        var answers = new List<string>();
        foreach (var path in paths)
        {
            answers.Add(await Client.GetStringAsync(path, Ct));
        }

        await using var context = database.CreateContext();
        answers.Add($"{(await context.PurchaseSuggestions.FindAsync([data.SuggestionId], Ct))!.Status}");
        return string.Join('\n', answers);
    }

    [Theory]
    [MemberData(nameof(EndpointsWithId))]
    public async Task IdOfAnotherCompany_ShouldAnswerAsIfItDidNotExistAndChangeNothing(string method, string route)
    {
        var data = await GivenDataOfTheFirstCompanyAsync();
        var before = await SnapshotAsync(data);
        using var intruder = OfSecondCompany();

        var refused = await ReadProblemAsync(await CallAsync(intruder, method, route, data), HttpStatusCode.NotFound);

        // The same answer as an id that nobody has.
        var nobody = new Data(data.Product with { Id = Guid.NewGuid() }, Guid.NewGuid(), Guid.NewGuid());
        var unknown = await ReadProblemAsync(await CallAsync(intruder, method, route, nobody), HttpStatusCode.NotFound);
        CodeOf(refused).ShouldBe(CodeOf(unknown));
        (await SnapshotAsync(data)).ShouldBe(before);

        // The owner does reach it, even if a rule refuses the change.
        var ofOwner = (await CallAsync(Client, method, route, data)).StatusCode;
        ofOwner.ShouldBeOneOf(
            HttpStatusCode.OK, HttpStatusCode.Created, HttpStatusCode.NoContent, HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity);
    }

    [Theory]
    [MemberData(nameof(Lists))]
    public async Task List_ShouldNotShowTheDataOfAnotherCompany(string route)
    {
        var data = await GivenDataOfTheFirstCompanyAsync();
        using var intruder = OfSecondCompany();
        var (url, mark) = route switch
        {
            "/api/products" => ($"{route}?search={data.Product.Sku}", data.Product.Sku),
            "/api/replenishment" or "/api/purchase-suggestions" or "/api/reports/abc" => ($"{route}?pageSize=100", data.Product.Sku),
            "/api/sales-orders" => ($"{route}?pageSize=100", data.OrderId.ToString()),
            _ => throw new InvalidOperationException($"Tell this test how '{route}' shows the data."),
        };

        (await Client.GetStringAsync(url, Ct)).ShouldContain(mark);
        (await intruder.GetStringAsync(url, Ct)).ShouldNotContain(mark);
    }

    [Fact]
    public async Task OrderWithAProductOfAnotherCompany_ShouldBeRefused()
    {
        var product = await CreateProductAsync();
        using var intruder = OfSecondCompany();

        var response = await intruder.PostAsJsonAsync("/api/sales-orders", NewOrder(product.Id), Json, Ct);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.NotFound)).ShouldBe("product.not_found");
    }

    [Fact]
    public async Task SameSku_ShouldBeFreeInAnotherCompany()
    {
        var product = await CreateProductAsync();
        using var other = OfSecondCompany();

        (await other.PostAsJsonAsync("/api/products", NewProduct(product.Sku), Json, Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);

        CodeOf(await ReadProblemAsync(await other.PostAsJsonAsync("/api/products", NewProduct(product.Sku), Json, Ct), HttpStatusCode.Conflict))
            .ShouldBe("product.duplicate_sku");
    }

    // The company comes only from the token: anything else in the request is ignored.
    [Fact]
    public async Task CompanyInTheRequest_ShouldBeIgnored()
    {
        var product = await CreateProductAsync();
        using var intruder = OfSecondCompany();
        intruder.DefaultRequestHeaders.Add("x-stockflow-tenant", TestCompanies.First.ToString());

        var read = await intruder.GetAsync($"/api/products/{product.Id}?tenantId={TestCompanies.First}&companyId={TestCompanies.First}", Ct);
        read.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var body = new { sku = UniqueSku(), name = "Parafuso", unitCost = 1, leadTimeDays = 1, tenantId = TestCompanies.First, companyId = TestCompanies.First };
        var created = await (await intruder.PostAsJsonAsync("/api/products", body, Json, Ct)).Content.ReadFromJsonAsync<JsonElement>(Json, Ct);
        (await Client.GetAsync($"/api/products/{created.GetProperty("id").GetGuid()}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
