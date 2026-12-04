using System.Net;
using System.Text.Json.Nodes;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

public class OpenApiTests(SqlServerFixture database) : ApiTestBase(database)
{
    private async Task<JsonNode> GetDocumentAsync()
    {
        var json = await Client.GetStringAsync("/openapi/v1.json", Ct);
        return JsonNode.Parse(json)!;
    }

    [Fact]
    public async Task OpenApiDocument_ShouldDescribeAllEndpoints()
    {
        var paths = (await GetDocumentAsync())["paths"]!.AsObject().Select(p => p.Key).ToList();

        paths.ShouldContain("/api/products");
        paths.ShouldContain("/api/products/{id}");
        paths.ShouldContain("/api/products/{productId}/stock");
        paths.ShouldContain("/api/products/{productId}/stock/movements");
        paths.ShouldContain("/api/sales-orders");
        paths.ShouldContain("/api/sales-orders/{id}");
        paths.ShouldContain("/api/sales-orders/{id}/ship");
        paths.ShouldContain("/api/sales-orders/{id}/cancel");
        paths.ShouldContain("/api/sales-orders/{id}/reserve");
        paths.ShouldContain("/api/reports/abc");
        paths.ShouldContain("/api/reports/stock");
        paths.ShouldContain("/api/replenishment");
        paths.ShouldContain("/api/purchase-suggestions");
        paths.ShouldContain("/api/purchase-suggestions/{id}/approve");
        paths.ShouldContain("/api/purchase-suggestions/{id}/reject");
    }

    // Validation runs in the Application pipeline, so each endpoint has to declare its 400 itself.
    [Theory]
    [InlineData("/api/products", "post")]
    [InlineData("/api/products", "get")]
    [InlineData("/api/products/{id}", "put")]
    [InlineData("/api/products/{productId}/stock/movements", "post")]
    [InlineData("/api/products/{productId}/stock/movements", "get")]
    [InlineData("/api/sales-orders", "post")]
    [InlineData("/api/sales-orders", "get")]
    [InlineData("/api/reports/abc", "get")]
    [InlineData("/api/replenishment", "get")]
    [InlineData("/api/purchase-suggestions", "get")]
    public async Task ValidatedOperations_ShouldDocumentTheValidationProblem(string path, string method)
    {
        var responses = (await GetDocumentAsync())["paths"]![path]![method]!["responses"]!.AsObject();

        responses.ContainsKey("400").ShouldBeTrue($"{method.ToUpperInvariant()} {path} does not document 400.");
    }

    [Fact]
    public async Task OpenApiDocument_ShouldHaveExamplesAndDescriptions()
    {
        var schemas = (await GetDocumentAsync())["components"]!["schemas"]!;

        // OpenAPI 3.1 (JSON Schema 2020-12) uses an "examples" array instead of "example".
        var sku = schemas["CreateProductRequest"]!["properties"]!["sku"]!;
        sku["examples"]![0]!.GetValue<string>().ShouldBe("PAR-M8-50");
        sku["description"]!.GetValue<string>().ShouldContain("Stock keeping unit");

        schemas["RegisterMovementRequest"]!["properties"]!["reason"]!["examples"].ShouldNotBeNull();
    }

    [Fact]
    public async Task OpenApiDocument_ShouldDescribeOperations()
    {
        var paths = (await GetDocumentAsync())["paths"]!;

        paths["/api/products"]!["post"]!["summary"]!.GetValue<string>().ShouldContain("Creates a product");
        paths["/api/products/{productId}/stock/movements"]!["post"]!["description"]!.GetValue<string>()
            .ShouldContain("stock.insufficient_stock");
    }

    [Fact]
    public async Task OpenApiDocument_ShouldDescribeMovementTypeAsString()
    {
        var schemas = (await GetDocumentAsync())["components"]!["schemas"]!;

        var values = schemas["StockMovementType"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>());

        values.ShouldBe(["Inbound", "Outbound", "Adjustment", "Sale"]);
    }

    [Fact]
    public async Task OpenApiDocument_ShouldDescribeSalesOrderStatusAsString()
    {
        var schemas = (await GetDocumentAsync())["components"]!["schemas"]!;

        var values = schemas["SalesOrderStatus"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>());

        values.ShouldBe(["Created", "AwaitingStock", "Reserved", "Shipped", "Cancelled"]);
    }

    [Fact]
    public async Task OpenApiDocument_ShouldDescribeSalesOrderOperations()
    {
        var paths = (await GetDocumentAsync())["paths"]!;

        paths["/api/sales-orders"]!["post"]!["description"]!.GetValue<string>().ShouldContain("all or nothing");
        paths["/api/sales-orders/{id}/ship"]!["post"]!["description"]!.GetValue<string>().ShouldContain("Sale");
        paths["/api/sales-orders/{id}/ship"]!["post"]!["responses"]!.AsObject().ContainsKey("422").ShouldBeTrue();
    }

    [Fact]
    public async Task OpenApiDocument_ShouldDescribeTheAbcReport()
    {
        var document = await GetDocumentAsync();

        var values = document["components"]!["schemas"]!["AbcClass"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>());
        values.ShouldBe(["A", "B", "C"]);
        document["paths"]!["/api/reports/abc"]!["get"]!["description"]!.GetValue<string>()
            .ShouldContain("the product that crosses a line stays in the higher class");
    }

    [Fact]
    public async Task Root_ShouldRedirectToSwaggerUi()
    {
        var response = await Client.GetAsync("/", Ct);
        var swagger = await Client.GetAsync("/swagger/index.html", Ct);

        response.RequestMessage!.RequestUri!.AbsolutePath.ShouldStartWith("/swagger");
        swagger.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OpenApiDocument_ShouldDescribeTheLoginAndWhoCanCallEachOperation()
    {
        var document = await GetDocumentAsync();
        var abc = document["paths"]!["/api/reports/abc"]!["get"]!;
        var login = document["paths"]!["/api/auth/login"]!["post"]!;

        document["components"]!["securitySchemes"]!["Bearer"]!["scheme"]!.GetValue<string>().ShouldBe("bearer");
        abc["security"]!.AsArray().ShouldHaveSingleItem()!.AsObject().Select(scheme => scheme.Key).ShouldBe(["Bearer"]);
        abc["description"]!.GetValue<string>().ShouldStartWith("**Roles:** Manager.");
        abc["responses"]!.AsObject().Select(response => response.Key).ShouldBe(["200", "401", "403", "400"], ignoreOrder: true);
        login["security"].ShouldBeNull();
    }
}
