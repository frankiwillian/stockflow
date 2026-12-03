using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Infrastructure.Messaging;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Messaging;

/// <summary>The whole path: stock leaves through the Api, and the Worker's consumers suggest the purchase.</summary>
public sealed class PurchaseSuggestionFlowTests(IsolatedDatabaseFixture database, RabbitMqFixture broker)
    : WorkerFlowTestBase(database, broker)
{
    /// <summary>Manual demand of 10 a day and lead time of 9 days: the reorder point is 90 and the EOQ is 276.</summary>
    private Task<ProductResponse> CreateProductWithDemandAsync() => CreateProductAsync(
        NewProduct() with { UnitCost = 20m, LeadTimeDays = 9, PackMultiple = 12, ManualDailyDemand = 10m });

    /// <summary>The product of the example in docs/produto/visao.md, with the sales behind its average of 10 and deviation of 4.</summary>
    private async Task<Guid> SaveProductOfTheVisionAsync(int available)
    {
        var product = Product.Create(Sku.Create(UniqueSku()), "Parafuso", 20m, 9, packMultiple: 12);
        var item = StockItem.Create(product.Id);
        var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var movements = new List<StockMovement> { item.Receive(available + 330, "estoquista", today.AddDays(-34)) };
        for (var day = 33; day >= 1; day--)
        {
            var at = today.AddDays(-day);
            var order = SalesOrder.Create(1, "Loja Centro", [(product.Id, day <= 4 ? 18 : day <= 8 ? 2 : 10)], "vendedor", at);
            order.Reserve([item], "vendedor", at);
            movements.AddRange(order.Ship([item], "vendedor", at));
        }

        await using var context = Database.CreateContext();
        context.Products.Add(product);
        context.StockItems.Add(item);
        context.StockMovements.AddRange(movements);
        await context.SaveChangesAsync(Ct);
        return product.Id;
    }

    private async Task<List<PurchaseSuggestionResponse>> ListAsync(Guid productId)
    {
        await WaitUntilSettledAsync();
        var page = await Client.GetFromJsonAsync<PagedResult<PurchaseSuggestionResponse>>(
            "/api/purchase-suggestions?pageSize=100", Json, Ct);
        return [.. page!.Items.Where(suggestion => suggestion.ProductId == productId)];
    }

    private async Task DecideAsync(Guid id, string decision) =>
        (await Client.PostAsync($"/api/purchase-suggestions/{id}/{decision}", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

    private async Task<uint> CountDeadAsync() =>
        await Broker.CountAsync(RabbitMqTopology.DeadLetterQueue(PurchasingConsumers.ReorderPointQueue), Ct)
        + await Broker.CountAsync(RabbitMqTopology.DeadLetterQueue(PurchasingConsumers.SuggestionQueue), Ct);

    [Fact]
    public async Task SaleThatReachesTheReorderPoint_ShouldSuggestThePurchaseOfTheVision()
    {
        using var worker = await StartWorkerAsync();
        var productId = await SaveProductOfTheVisionAsync(available: 113);

        await WaitForStatusAsync((await CreateOrderAsync(productId, 2)).Id, SalesOrderStatus.Reserved);
        (await ListAsync(productId)).ShouldBeEmpty();

        await WaitForStatusAsync((await CreateOrderAsync(productId, 1)).Id, SalesOrderStatus.Reserved);
        var suggestion = (await ListAsync(productId)).ShouldHaveSingleItem();

        (suggestion.Available, suggestion.ReorderPoint, suggestion.Quantity).ShouldBe((110, 110, 276));
        suggestion.Status.ShouldBe(PurchaseSuggestionStatus.Open);
        await worker.StopAsync(Ct);
    }

    [Theory]
    [InlineData(StockMovementType.Outbound, 10)]
    [InlineData(StockMovementType.Adjustment, -10)]
    public async Task MovementThatReachesTheReorderPoint_ShouldSuggestThePurchase(StockMovementType type, int quantity)
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductWithDemandAsync();
        await ReceiveAsync(product.Id, 100);
        (await ListAsync(product.Id)).ShouldBeEmpty();

        await ReceiveAsync(product.Id, quantity, type);

        (await ListAsync(product.Id)).ShouldHaveSingleItem().Available.ShouldBe(90);
        await worker.StopAsync(Ct);
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task AfterADecision_ShouldSuggestAgainOnlyWhenAnArrivalIsNotEnough(string decision)
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductWithDemandAsync();
        await ReceiveAsync(product.Id, 100);
        await ReceiveAsync(product.Id, 20, StockMovementType.Outbound);
        var first = (await ListAsync(product.Id)).ShouldHaveSingleItem();
        await DecideAsync(first.Id, decision);

        // Still falling: the purchase may be on its way, or the buyer does not want it.
        await ReceiveAsync(product.Id, 20, StockMovementType.Outbound);
        (await ListAsync(product.Id)).ShouldHaveSingleItem().Id.ShouldBe(first.Id);

        await ReceiveAsync(product.Id, 5);

        var suggestions = await ListAsync(product.Id);
        suggestions.Count.ShouldBe(2);
        (suggestions[0].Status, suggestions[0].Available).ShouldBe((PurchaseSuggestionStatus.Open, 65));
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task CrossingAgainWithAnOpenSuggestion_ShouldNotRepeatIt()
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductWithDemandAsync();
        await ReceiveAsync(product.Id, 100);
        await ReceiveAsync(product.Id, 10, StockMovementType.Outbound);
        var open = (await ListAsync(product.Id)).ShouldHaveSingleItem();

        await ReceiveAsync(product.Id, 50);
        await ReceiveAsync(product.Id, 60, StockMovementType.Outbound);

        (await ListAsync(product.Id)).ShouldHaveSingleItem().Id.ShouldBe(open.Id);
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task ProductWithoutDemand_ShouldNotBeSuggested()
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductAsync();
        await ReceiveAsync(product.Id, 5);

        await ReceiveAsync(product.Id, 5, StockMovementType.Outbound);

        (await ListAsync(product.Id)).ShouldBeEmpty();
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task SeveralAlertsWithTwoWorkers_ShouldLeaveOneOpenSuggestionAndNoFailure()
    {
        var product = await CreateProductWithDemandAsync();
        await using (var scope = Services.CreateCompanyScope())
        {
            var outbox = scope.ServiceProvider.GetRequiredService<IEventOutbox>();
            for (var i = 0; i < 10; i++)
            {
                outbox.Add(new StockBelowReorderPoint(Guid.CreateVersion7(), DateTimeOffset.UtcNow, product.Id, 90, 90, 276));
            }

            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
        }

        using var first = await StartWorkerAsync();
        using var second = await StartWorkerAsync();

        (await ListAsync(product.Id)).ShouldHaveSingleItem();
        (await CountDeadAsync()).ShouldBe(0u);
        await Task.WhenAll(first.StopAsync(Ct), second.StopAsync(Ct));
    }

    [Fact]
    public async Task ProductRestockedWhileTheWorkerWasDown_ShouldNotBeSuggested()
    {
        var product = await CreateProductWithDemandAsync();
        await ReceiveAsync(product.Id, 100);
        await ReceiveAsync(product.Id, 10, StockMovementType.Outbound);
        await ReceiveAsync(product.Id, 276);

        using var worker = await StartWorkerAsync();

        (await ListAsync(product.Id)).ShouldBeEmpty();
        await worker.StopAsync(Ct);
    }
}
