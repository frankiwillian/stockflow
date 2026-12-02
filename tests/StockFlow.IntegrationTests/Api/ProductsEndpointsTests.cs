using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

public class ProductsEndpointsTests(SqlServerFixture database) : ApiTestBase(database)
{
    [Fact]
    public async Task CreateProduct_ShouldReturn201WithLocation()
    {
        var request = NewProduct(sku: UniqueSku().ToLowerInvariant()) with { ServiceLevel = 99m, PackMultiple = 50 };

        var response = await Client.PostAsJsonAsync("/api/products", request, Json, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<ProductResponse>(Json, Ct))!;
        response.Headers.Location!.ToString().ShouldBe($"/api/products/{created.Id}");
        created.Sku.ShouldBe(request.Sku.ToUpperInvariant());
        created.ServiceLevel.ShouldBe(99m);
        created.PackMultiple.ShouldBe(50);

        var fetched = await Client.GetFromJsonAsync<ProductResponse>(response.Headers.Location, Json, Ct);
        fetched.ShouldBe(created);
    }

    [Fact]
    public async Task CreateProduct_ShouldStartWithZeroBalance()
    {
        var product = await CreateProductAsync();

        var balance = await Client.GetFromJsonAsync<StockBalanceResponse>($"/api/products/{product.Id}/stock", Json, Ct);

        balance!.OnHand.ShouldBe(0);
        balance.Available.ShouldBe(0);
    }

    [Fact]
    public async Task CreateProduct_WithInvalidBody_ShouldReturn400ValidationProblem()
    {
        var request = NewProduct() with { Name = "", UnitCost = 0, ServiceLevel = 96m };

        var response = await Client.PostAsJsonAsync("/api/products", request, Json, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json, Ct))!;
        problem.Errors.Keys.ShouldBe(["Name", "UnitCost", "ServiceLevel"], ignoreOrder: true);
    }

    [Fact]
    public async Task CreateProduct_WithInvalidSkuFormat_ShouldReturn400()
    {
        var response = await Client.PostAsJsonAsync("/api/products", NewProduct(sku: "AB--C"), Json, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json, Ct))!;
        problem.Errors.Keys.ShouldBe(["Sku"]);
    }

    [Fact]
    public async Task ListProducts_WithTooLongSearch_ShouldReturn400()
    {
        var response = await Client.GetAsync($"/api/products?search={new string('a', 201)}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json, Ct))!;
        problem.Errors.Keys.ShouldBe(["Search"]);
    }

    [Fact]
    public async Task CreateProduct_WithMalformedJson_ShouldReturn400()
    {
        using var content = new StringContent("{ \"sku\": ", System.Text.Encoding.UTF8, "application/json");

        var response = await Client.PostAsync("/api/products", content, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateProduct_WithDuplicateSku_ShouldReturn409()
    {
        var existing = await CreateProductAsync();

        var response = await Client.PostAsJsonAsync("/api/products", NewProduct(sku: existing.Sku.ToLowerInvariant()), Json, Ct);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.Conflict)).ShouldBe("product.duplicate_sku");
    }

    [Fact]
    public async Task GetProduct_Unknown_ShouldReturn404()
    {
        var response = await Client.GetAsync($"/api/products/{Guid.NewGuid()}", Ct);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.NotFound)).ShouldBe("product.not_found");
    }

    [Fact]
    public async Task UpdateProduct_ShouldChangeValues()
    {
        var product = await CreateProductAsync();
        var request = new UpdateProductRequest
        {
            Name = "Parafuso M10",
            UnitCost = 2.5m,
            LeadTimeDays = 14,
            ServiceLevel = 90m,
            PackMultiple = 10,
            ManualDailyDemand = 3m,
        };

        var response = await Client.PutAsJsonAsync($"/api/products/{product.Id}", request, Json, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await Client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}", Json, Ct);
        updated!.Sku.ShouldBe(product.Sku);
        updated.Name.ShouldBe("Parafuso M10");
        updated.UnitCost.ShouldBe(2.5m);
        updated.LeadTimeDays.ShouldBe(14);
        updated.ServiceLevel.ShouldBe(90m);
        updated.PackMultiple.ShouldBe(10);
        updated.ManualDailyDemand.ShouldBe(3m);
    }

    [Fact]
    public async Task UpdateProduct_Unknown_ShouldReturn404()
    {
        var request = new UpdateProductRequest { Name = "X", UnitCost = 1m, LeadTimeDays = 1 };

        var response = await Client.PutAsJsonAsync($"/api/products/{Guid.NewGuid()}", request, Json, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ListProducts_ShouldPageAndSearch()
    {
        var marker = $"Lista {Guid.NewGuid():N}";
        var created = new List<ProductResponse>();
        for (var i = 0; i < 3; i++)
        {
            created.Add(await CreateProductAsync(NewProduct(name: $"{marker} {i}")));
        }

        var page1 = await Client.GetFromJsonAsync<PagedResult<ProductResponse>>(
            $"/api/products?search={Uri.EscapeDataString(marker)}&page=1&pageSize=2", Json, Ct);
        var page2 = await Client.GetFromJsonAsync<PagedResult<ProductResponse>>(
            $"/api/products?search={Uri.EscapeDataString(marker)}&page=2&pageSize=2", Json, Ct);

        page1!.TotalCount.ShouldBe(3);
        page1.Items.Count.ShouldBe(2);
        page2!.Items.Count.ShouldBe(1);
        page1.Items.Concat(page2.Items).Select(p => p.Sku)
            .ShouldBe(created.Select(p => p.Sku).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ListProducts_BySku_ShouldFindExactMatch()
    {
        var product = await CreateProductAsync();

        var result = await Client.GetFromJsonAsync<PagedResult<ProductResponse>>(
            $"/api/products?search={product.Sku.ToLowerInvariant()}", Json, Ct);

        result!.Items.ShouldHaveSingleItem().Id.ShouldBe(product.Id);
    }

    [Fact]
    public async Task ListProducts_WithDefaults_ShouldUsePage1Of20()
    {
        var result = await Client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/products", Json, Ct);

        result!.Page.ShouldBe(1);
        result.PageSize.ShouldBe(20);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=30000000&pageSize=100")]
    public async Task ListProducts_WithInvalidPaging_ShouldReturn400(string query)
    {
        var response = await Client.GetAsync($"/api/products?{query}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeleteProduct_WithoutMovements_ShouldReturn204()
    {
        var product = await CreateProductAsync();

        var response = await Client.DeleteAsync($"/api/products/{product.Id}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await Client.GetAsync($"/api/products/{product.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteProduct_WithMovements_ShouldReturn409()
    {
        var product = await CreateProductAsync();
        await Client.PostAsJsonAsync(
            $"/api/products/{product.Id}/stock/movements",
            new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = 1 },
            Json,
            Ct);

        var response = await Client.DeleteAsync($"/api/products/{product.Id}", Ct);

        CodeOf(await ReadProblemAsync(response, HttpStatusCode.Conflict)).ShouldBe("product.has_movements");
    }

    [Fact]
    public async Task DeleteProduct_Unknown_ShouldReturn404()
    {
        var response = await Client.DeleteAsync($"/api/products/{Guid.NewGuid()}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
