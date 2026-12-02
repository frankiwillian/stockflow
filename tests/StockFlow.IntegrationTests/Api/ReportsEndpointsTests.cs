using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StockFlow.Application.Reports;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Stock;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

// Only one test writes data: the curve covers the whole database.
public class ReportsEndpointsTests(IsolatedDatabaseFixture database)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>
{
    private async Task<Guid> CreateProductAsync(string sku, decimal unitCost) =>
        (await CreateProductAsync(NewProduct(sku) with { UnitCost = unitCost })).Id;

    private async Task PostAsync<TRequest>(string url, TRequest body)
    {
        var response = await Client.PostAsJsonAsync(url, body, Json, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private Task ReceiveAsync(Guid productId, int quantity) =>
        PostAsync(
            $"/api/products/{productId}/stock/movements",
            new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = quantity });

    private async Task<Guid> CreateReservedOrderAsync(params (Guid ProductId, int Quantity)[] items)
    {
        var response = await Client.PostAsJsonAsync(
            "/api/sales-orders",
            new CreateSalesOrderRequest
            {
                CustomerName = "Loja Centro",
                Items = [.. items.Select(i => new SalesOrderLine { ProductId = i.ProductId, Quantity = i.Quantity })],
            },
            Json,
            Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Only the Api runs here, so the reservation that the Worker would do is asked for by hand.
        var order = (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
        (await Client.PostAsync($"/api/sales-orders/{order.Id}/reserve", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return order.Id;
    }

    [Fact]
    public async Task GetAbc_ShouldRankTheShippedOrders()
    {
        var bolt = await CreateProductAsync("BOLT-01", unitCost: 2m);
        var drill = await CreateProductAsync("DRILL-01", unitCost: 100m);
        var nut = await CreateProductAsync("NUT-01", unitCost: 1m);
        var idle = await CreateProductAsync("IDLE-01", unitCost: 5000m);
        foreach (var productId in new[] { bolt, drill, nut, idle })
        {
            await ReceiveAsync(productId, 100);
        }

        // 9 × 100 = 900, 40 × 2 = 80 and 20 × 1 = 20: 90%, 8% and 2%.
        var shipped = await CreateReservedOrderAsync((drill, 9), (bolt, 40), (nut, 20));
        (await Client.PostAsync($"/api/sales-orders/{shipped}/ship", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Reserved but not shipped: it is not a sale yet.
        await CreateReservedOrderAsync((idle, 1));

        var report = (await Client.GetFromJsonAsync<AbcReportResponse>("/api/reports/abc", Json, Ct))!;

        report.From.ShouldBe(report.To.AddMonths(-12).AddDays(1));
        report.ConsumptionValue.ShouldBe(1000m);
        report.Classes.Select(c => (c.Class, c.ProductCount, c.ConsumptionValue, c.Percentage)).ShouldBe(
        [
            (AbcClass.A, 1, 900m, 90m),
            (AbcClass.B, 1, 80m, 8m),
            (AbcClass.C, 2, 20m, 2m),
        ]);
        report.Products.TotalCount.ShouldBe(4);
        report.Products.Items
            .Select(p => (p.Sku, p.QuantitySold, p.UnitCost, p.ConsumptionValue, p.CumulativePercentage, p.Class))
            .ShouldBe(
            [
                ("DRILL-01", 9L, 100m, 900m, 90m, AbcClass.A),
                ("BOLT-01", 40L, 2m, 80m, 98m, AbcClass.B),
                ("NUT-01", 20L, 1m, 20m, 100m, AbcClass.C),
                ("IDLE-01", 0L, 5000m, 0m, 100m, AbcClass.C),
            ]);

        var secondPage = JsonNode.Parse(await Client.GetStringAsync("/api/reports/abc?page=2&pageSize=1", Ct))!;
        var item = secondPage["products"]!["items"]!.AsArray().ShouldHaveSingleItem()!;
        item["sku"]!.GetValue<string>().ShouldBe("BOLT-01");
        item["class"]!.GetValue<string>().ShouldBe("B");
        secondPage["classes"]!.AsArray().Count.ShouldBe(3);
    }

    [Theory]
    [InlineData("page=0", "Page")]
    [InlineData("pageSize=101", "PageSize")]
    public async Task GetAbc_WithInvalidPaging_ShouldReturn400(string query, string expectedField)
    {
        var problem = await ReadProblemAsync(await Client.GetAsync($"/api/reports/abc?{query}", Ct), HttpStatusCode.BadRequest);

        CodeOf(problem).ShouldBe("request.validation");
        problem.Extensions["errors"]!.ToString()!.ShouldContain(expectedField);
    }
}
