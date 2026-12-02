using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using StockFlow.Application.Common;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Stock;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

// Only one test writes data: the list covers the whole database.
public class ReplenishmentEndpointsTests(IsolatedDatabaseFixture database)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>
{
    /// <summary>Manual demand of 10 a day and lead time of 9 days: the reorder point is 90 and the EOQ is 276 (271 in packs of 12).</summary>
    private async Task<Guid> CreateProductAsync(string sku, int onHand)
    {
        var product = await CreateProductAsync(
            NewProduct(sku) with { UnitCost = 20m, LeadTimeDays = 9, PackMultiple = 12, ManualDailyDemand = 10m });

        if (onHand > 0)
        {
            var response = await Client.PostAsJsonAsync(
                $"/api/products/{product.Id}/stock/movements",
                new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = onHand },
                Json,
                Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        return product.Id;
    }

    private async Task ReserveAsync(Guid productId, int quantity)
    {
        var response = await Client.PostAsJsonAsync(
            "/api/sales-orders",
            new CreateSalesOrderRequest
            {
                CustomerName = "Loja Centro",
                Items = [new SalesOrderLine { ProductId = productId, Quantity = quantity }],
            },
            Json,
            Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Only the Api runs here, so the reservation that the Worker would do is asked for by hand.
        var order = (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
        (await Client.PostAsync($"/api/sales-orders/{order.Id}/reserve", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetReplenishment_ShouldReturnLevelsAndStatus()
    {
        await CreateProductAsync("A-OK", onHand: 91);
        var reserved = await CreateProductAsync("B-RESERVED", onHand: 100);
        await CreateProductAsync("C-EMPTY", onHand: 0);

        // Still 100 on hand, but only 90 available: the reservation takes it to the reorder point.
        await ReserveAsync(reserved, 10);

        var result = (await Client.GetFromJsonAsync<PagedResult<ReplenishmentResponse>>("/api/replenishment", Json, Ct))!;

        result.TotalCount.ShouldBe(3);
        result.Items.Select(item => (item.Sku, item.Available, item.Status)).ShouldBe(
        [
            ("C-EMPTY", 0, ReplenishmentStatus.Stockout),
            ("B-RESERVED", 90, ReplenishmentStatus.Attention),
            ("A-OK", 91, ReplenishmentStatus.Ok),
        ]);
        result.Items.ShouldAllBe(item =>
            item.SafetyStock == 0
            && item.ReorderPoint == 90
            && item.EconomicOrderQuantity == 276
            && item.DemandSource == DemandSource.Manual);

        var secondPage = JsonNode.Parse(await Client.GetStringAsync("/api/replenishment?page=2&pageSize=1", Ct))!;
        var item = secondPage["items"]!.AsArray().ShouldHaveSingleItem()!;
        item["sku"]!.GetValue<string>().ShouldBe("B-RESERVED");
        item["status"]!.GetValue<string>().ShouldBe("Attention");
        item["demandSource"]!.GetValue<string>().ShouldBe("Manual");
    }

    [Theory]
    [InlineData("page=0", "Page")]
    [InlineData("pageSize=101", "PageSize")]
    public async Task GetReplenishment_WithInvalidPaging_ShouldReturn400(string query, string expectedField)
    {
        var problem = await ReadProblemAsync(await Client.GetAsync($"/api/replenishment?{query}", Ct), HttpStatusCode.BadRequest);

        CodeOf(problem).ShouldBe("request.validation");
        problem.Extensions["errors"]!.ToString()!.ShouldContain(expectedField);
    }
}
