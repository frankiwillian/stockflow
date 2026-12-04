using System.Net;
using System.Net.Http.Json;
using StockFlow.Application.Products;
using StockFlow.Application.Reports;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

// Only one test, in a database of its own: the totals cover the whole company.
public class StockReportEndpointsTests(IsolatedDatabaseFixture database)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>
{
    private static async Task CreateProductAsync(HttpClient client, decimal unitCost, int onHand, int reserved = 0)
    {
        // With a manual demand of 1 a day and a lead time of 10 days, the reorder point is 10.
        var request = NewProduct() with { UnitCost = unitCost, LeadTimeDays = 10, ManualDailyDemand = 1m };
        var product = (await (await client.PostAsJsonAsync("/api/products", request, Json, Ct))
            .Content.ReadFromJsonAsync<ProductResponse>(Json, Ct))!;
        if (onHand > 0)
        {
            var movement = new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = onHand };
            (await client.PostAsJsonAsync($"/api/products/{product.Id}/stock/movements", movement, Json, Ct))
                .StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        if (reserved > 0)
        {
            var order = new CreateSalesOrderRequest
            {
                CustomerName = "Loja Centro",
                Items = [new SalesOrderLine { ProductId = product.Id, Quantity = reserved }],
            };
            var created = (await (await client.PostAsJsonAsync("/api/sales-orders", order, Json, Ct))
                .Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
            (await client.PostAsync($"/api/sales-orders/{created.Id}/reserve", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task GetStock_ShouldSumUpOnlyTheCompanyOfTheToken()
    {
        using var other = CreateClientAs(UserRole.Manager, TestCompanies.Second);
        await CreateProductAsync(Client, unitCost: 2.5m, onHand: 100, reserved: 95);
        await CreateProductAsync(Client, unitCost: 1.25m, onHand: 50);
        await CreateProductAsync(Client, unitCost: 10m, onHand: 0);
        await CreateProductAsync(other, unitCost: 7m, onHand: 3, reserved: 3);

        // 100 × 2.5 + 50 × 1.25 = 312.5, with the 95 that are reserved.
        (await Client.GetFromJsonAsync<StockReportResponse>("/api/reports/stock", Json, Ct)).ShouldBe(
            new StockReportResponse { StockValue = 312.5m, ProductCount = 3, StockoutCount = 1, AttentionCount = 1 });
        (await other.GetFromJsonAsync<StockReportResponse>("/api/reports/stock", Json, Ct)).ShouldBe(
            new StockReportResponse { StockValue = 21m, ProductCount = 1, StockoutCount = 1, AttentionCount = 0 });
    }
}
