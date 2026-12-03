using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Products;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Messaging;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Messaging;

/// <summary>The same Worker serves every company, and each event only reaches the data of its own.</summary>
public sealed class TenantIsolationFlowTests(IsolatedDatabaseFixture database, RabbitMqFixture broker)
    : WorkerFlowTestBase(database, broker)
{
    /// <summary>Manual demand of 10 a day and lead time of 9 days: the reorder point is 90.</summary>
    private static async Task<ProductResponse> CreateWithStockAsync(HttpClient client, string sku, int quantity)
    {
        var request = NewProduct(sku) with { UnitCost = 20m, LeadTimeDays = 9, PackMultiple = 12, ManualDailyDemand = 10m };
        var product = (await (await client.PostAsJsonAsync("/api/products", request, Json, Ct)).Content.ReadFromJsonAsync<ProductResponse>(Json, Ct))!;
        (await client.PostAsJsonAsync(
            $"/api/products/{product.Id}/stock/movements",
            new RegisterMovementRequest { Type = StockMovementType.Inbound, Quantity = quantity },
            Json,
            Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);
        return product;
    }

    private static async Task<SalesOrderResponse> OrderAsync(HttpClient client, Guid productId, int quantity)
    {
        var request = new CreateSalesOrderRequest { CustomerName = "Loja", Items = [new SalesOrderLine { ProductId = productId, Quantity = quantity }] };
        return (await (await client.PostAsJsonAsync("/api/sales-orders", request, Json, Ct)).Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
    }

    [Fact]
    public async Task EventsOfOneCompany_ShouldNotTouchAnotherWithTheSameSku()
    {
        using var worker = await StartWorkerAsync();
        using var second = CreateClientAs(UserRole.Manager, TestCompanies.Second);
        var sku = UniqueSku();
        var ofFirst = await CreateWithStockAsync(Client, sku, 100);
        var ofSecond = await CreateWithStockAsync(second, sku, 100);

        // Leaves 90 available in the first company: reserved and suggested by the Worker, through two events.
        var order = await OrderAsync(Client, ofFirst.Id, 10);
        await WaitForStatusAsync(order.Id, SalesOrderStatus.Reserved);
        await WaitUntilSettledAsync();

        await using (var context = Database.CreateContext(TestCompanies.First))
        {
            (await context.PurchaseSuggestions.SingleAsync(s => s.ProductId == ofFirst.Id, Ct)).Status.ShouldBe(PurchaseSuggestionStatus.Open);
        }

        await using (var context = Database.CreateContext(TestCompanies.Second))
        {
            (await context.PurchaseSuggestions.AnyAsync(Ct)).ShouldBeFalse();
            (await context.StockItems.SingleAsync(i => i.ProductId == ofSecond.Id, Ct)).Reserved.ShouldBe(0);
        }

        // And the Worker does serve the second one too.
        (await OrderAsync(second, ofSecond.Id, 10)).Number.ShouldBe(1);
        await WaitUntilSettledAsync();
        await using (var context = Database.CreateContext(TestCompanies.Second))
        {
            (await context.StockItems.SingleAsync(i => i.ProductId == ofSecond.Id, Ct)).Reserved.ShouldBe(10);
            (await context.PurchaseSuggestions.SingleAsync(Ct)).ProductId.ShouldBe(ofSecond.Id);
        }

        await worker.StopAsync(Ct);
    }

    // It cannot happen through the Api. If it did, the ids of the event would still not cross the wall.
    [Fact]
    public async Task EventWithIdsOfAnotherCompany_ShouldChangeNothing()
    {
        using var second = CreateClientAs(UserRole.Manager, TestCompanies.Second);
        var product = await CreateWithStockAsync(second, UniqueSku(), 50);
        var order = await OrderAsync(second, product.Id, 10);

        var released = new StockBecameAvailable(Guid.CreateVersion7(), DateTimeOffset.UtcNow, [product.Id]);
        await using (var scope = Services.CreateCompanyScope(TestCompanies.First))
        {
            // Only the events of the first company stay, so nothing else reserves the order.
            var context = Database.CreateContext();
            await context.OutboxMessages.ExecuteDeleteAsync(Ct);
            await context.DisposeAsync();

            var outbox = scope.ServiceProvider.GetRequiredService<IEventOutbox>();
            outbox.Add(new SalesOrderCreated(Guid.CreateVersion7(), DateTimeOffset.UtcNow, order.Id));
            outbox.Add(released);
            outbox.Add(new StockBelowReorderPoint(Guid.CreateVersion7(), DateTimeOffset.UtcNow, product.Id, 50, 90, 276));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
        }

        using var worker = await StartWorkerAsync();
        // The order and the product do not exist for the first company, and no order of it waits for stock.
        await Broker.TakeAsync(RabbitMqTopology.DeadLetterQueue(ReservationConsumers.CreatedOrderQueue), Ct);
        await Broker.TakeAsync(RabbitMqTopology.DeadLetterQueue(PurchasingConsumers.SuggestionQueue), Ct);
        await WaitUntilHandledAsync(released.EventId);
        await worker.StopAsync(Ct);

        // Nor a suggestion of one company for the product of the other, which would also block the right one.
        await using (var first = Database.CreateContext(TestCompanies.First))
        {
            (await first.PurchaseSuggestions.AnyAsync(s => s.ProductId == product.Id, Ct)).ShouldBeFalse();
        }

        await using var check = Database.CreateContext(TestCompanies.Second);
        (await check.SalesOrders.SingleAsync(o => o.Id == order.Id, Ct)).Status.ShouldBe(SalesOrderStatus.Created);
        (await check.StockItems.SingleAsync(i => i.ProductId == product.Id, Ct)).Reserved.ShouldBe(0);
        (await check.PurchaseSuggestions.AnyAsync(s => s.ProductId == product.Id, Ct)).ShouldBeFalse();
    }

    private async Task WaitUntilHandledAsync(Guid eventId)
    {
        await using var context = Database.CreateContext();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!await context.ProcessedMessages.AnyAsync(m => m.EventId == eventId, Ct))
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue("The event was not handled.");
            await Task.Delay(50, Ct);
        }
    }
}
