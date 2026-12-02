using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StockFlow.Application;
using StockFlow.Application.Common;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Messaging;
using StockFlow.IntegrationTests.Api;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Messaging;

/// <summary>The whole path: the Api saves, and the Worker's consumers reserve through a real RabbitMQ and SQL Server.</summary>
public sealed class StockReservationFlowTests(IsolatedDatabaseFixture database, RabbitMqFixture broker)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>, IClassFixture<RabbitMqFixture>
{
    private sealed class WorkerUser : ICurrentUser
    {
        public string Name => "system";
    }

    private async Task<IHost> StartWorkerAsync()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(
        [
            new("ConnectionStrings:RabbitMQ", broker.ConnectionString),
            new("ConnectionStrings:SqlServer", database.ConnectionString),
        ]);
        builder.Services.AddSingleton(new RabbitMqOptions
        {
            RetryDelays = [TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)],
            ReconnectDelay = TimeSpan.FromMilliseconds(200),
        });
        builder.Services.AddSingleton(new OutboxOptions { PollingInterval = TimeSpan.FromMilliseconds(50) });
        builder.Services.AddApplication();
        builder.Services.AddInfrastructure();
        builder.Services.AddSingleton<ICurrentUser, WorkerUser>();
        builder.Services.AddReservationConsumers();
        builder.Services.AddEventConsumers();
        builder.Services.AddOutboxPublisher();
        var host = builder.Build();
        await host.StartAsync(Ct);
        return host;
    }

    private async Task ReceiveAsync(Guid productId, int quantity, StockMovementType type = StockMovementType.Inbound) =>
        (await Client.PostAsJsonAsync(
            $"/api/products/{productId}/stock/movements",
            new RegisterMovementRequest { Type = type, Quantity = quantity, Reason = "Teste" },
            Json,
            Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);

    private async Task<SalesOrderResponse> CreateOrderAsync(Guid productId, int quantity)
    {
        var request = new CreateSalesOrderRequest
        {
            CustomerName = "Loja Centro",
            Items = [new SalesOrderLine { ProductId = productId, Quantity = quantity }],
        };
        var response = await Client.PostAsJsonAsync("/api/sales-orders", request, Json, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var order = (await response.Content.ReadFromJsonAsync<SalesOrderResponse>(Json, Ct))!;
        order.Status.ShouldBe(SalesOrderStatus.Created);
        return order;
    }

    private async Task CancelAsync(Guid orderId) =>
        (await Client.PostAsync($"/api/sales-orders/{orderId}/cancel", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

    private async Task<SalesOrderResponse> GetOrderAsync(Guid id) =>
        (await Client.GetFromJsonAsync<SalesOrderResponse>($"/api/sales-orders/{id}", Json, Ct))!;

    private async Task<StockBalanceResponse> BalanceAsync(Guid productId) =>
        (await Client.GetFromJsonAsync<StockBalanceResponse>($"/api/products/{productId}/stock", Json, Ct))!;

    private async Task<SalesOrderResponse> WaitForStatusAsync(Guid id, SalesOrderStatus status)
    {
        var order = await GetOrderAsync(id);
        for (var deadline = DateTime.UtcNow.AddSeconds(30); order.Status != status; order = await GetOrderAsync(id))
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue($"The order is {order.Status}, expected {status}.");
            await Task.Delay(50, Ct);
        }

        return order;
    }

    /// <summary>Every event saved so far was published and handled by its consumer.</summary>
    private async Task WaitUntilSettledAsync()
    {
        await using var context = database.CreateContext();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (await context.OutboxMessages.AnyAsync(
            m => m.PublishedAt == null || !context.ProcessedMessages.Any(p => p.EventId == m.EventId), Ct))
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue("Some event was not handled.");
            await Task.Delay(50, Ct);
        }
    }

    [Fact]
    public async Task NewOrder_ShouldBeReservedByTheWorker()
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductAsync();
        await ReceiveAsync(product.Id, 10);

        var created = await CreateOrderAsync(product.Id, 3);

        var order = await WaitForStatusAsync(created.Id, SalesOrderStatus.Reserved);
        order.StatusChangedBy.ShouldBe("system");
        var balance = await BalanceAsync(product.Id);
        balance.Reserved.ShouldBe(3);
        balance.Available.ShouldBe(7);
        await worker.StopAsync(Ct);
    }

    [Theory]
    [InlineData(StockMovementType.Inbound)]
    [InlineData(StockMovementType.Adjustment)]
    public async Task StockArrival_ShouldReserveTheWaitingOrdersOldestFirst(StockMovementType type)
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductAsync();
        var first = await CreateOrderAsync(product.Id, 5);
        var tooBig = await CreateOrderAsync(product.Id, 10);
        var small = await CreateOrderAsync(product.Id, 3);
        var last = await CreateOrderAsync(product.Id, 5);
        await WaitForStatusAsync(first.Id, SalesOrderStatus.AwaitingStock);
        await WaitForStatusAsync(tooBig.Id, SalesOrderStatus.AwaitingStock);
        await WaitForStatusAsync(small.Id, SalesOrderStatus.AwaitingStock);
        await WaitForStatusAsync(last.Id, SalesOrderStatus.AwaitingStock);

        // Enough for the first and the small one. Newest first, the last one would take it from the first.
        await ReceiveAsync(product.Id, 8, type);

        await WaitForStatusAsync(first.Id, SalesOrderStatus.Reserved);
        await WaitForStatusAsync(small.Id, SalesOrderStatus.Reserved);
        (await GetOrderAsync(tooBig.Id)).Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        (await GetOrderAsync(last.Id)).Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        (await BalanceAsync(product.Id)).Available.ShouldBe(0);
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task CancelledReservation_ShouldGoToTheWaitingOrder()
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductAsync();
        await ReceiveAsync(product.Id, 5);
        var reserved = await CreateOrderAsync(product.Id, 5);
        await WaitForStatusAsync(reserved.Id, SalesOrderStatus.Reserved);
        var waiting = await CreateOrderAsync(product.Id, 5);
        await WaitForStatusAsync(waiting.Id, SalesOrderStatus.AwaitingStock);

        await CancelAsync(reserved.Id);

        await WaitForStatusAsync(waiting.Id, SalesOrderStatus.Reserved);
        (await BalanceAsync(product.Id)).Reserved.ShouldBe(5);
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task OrderCancelledBeforeTheWorkerRuns_ShouldStayCancelledWithoutAnError()
    {
        var product = await CreateProductAsync();
        await ReceiveAsync(product.Id, 10);
        var order = await CreateOrderAsync(product.Id, 3);
        await CancelAsync(order.Id);

        using var worker = await StartWorkerAsync();
        await WaitUntilSettledAsync();

        (await GetOrderAsync(order.Id)).Status.ShouldBe(SalesOrderStatus.Cancelled);
        (await BalanceAsync(product.Id)).Reserved.ShouldBe(0);
        (await broker.CountAsync(RabbitMqTopology.DeadLetterQueue(ReservationConsumers.CreatedOrderQueue), Ct)).ShouldBe(0u);
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task PendingOrders_ShouldIncludeTheOnesJustCreatedAndNothingElse()
    {
        var product = await CreateProductAsync();
        var other = await CreateProductAsync();
        var waiting = await CreateOrderAsync(product.Id, 3);
        (await Client.PostAsync($"/api/sales-orders/{waiting.Id}/reserve", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var cancelled = await CreateOrderAsync(product.Id, 3);
        await CancelAsync(cancelled.Id);
        var created = await CreateOrderAsync(product.Id, 3);
        await CreateOrderAsync(other.Id, 3);

        await using var scope = Services.CreateAsyncScope();
        var pending = await scope.ServiceProvider.GetRequiredService<ISalesOrderRepository>()
            .ListPendingReservationAsync([product.Id], Ct);

        pending.Select(o => (o.Id, o.Status)).ShouldBe(
            [(waiting.Id, SalesOrderStatus.AwaitingStock), (created.Id, SalesOrderStatus.Created)]);
    }

    [Fact]
    public async Task OrderCreatedDeliveredTwice_ShouldReserveOnce()
    {
        using var worker = await StartWorkerAsync();
        var product = await CreateProductAsync();
        await ReceiveAsync(product.Id, 10);
        var order = await CreateOrderAsync(product.Id, 3);
        await WaitForStatusAsync(order.Id, SalesOrderStatus.Reserved);
        await WaitUntilSettledAsync();

        await using (var context = database.CreateContext())
        {
            await context.OutboxMessages.Where(m => m.EventType == SalesOrderCreated.EventType).ExecuteUpdateAsync(
                update => update.SetProperty(m => m.PublishedAt, (DateTimeOffset?)null), Ct);
        }

        // Sent after the repeated one, to the same queue: when it is done, so is the other.
        var last = await CreateOrderAsync(product.Id, 1);
        await WaitForStatusAsync(last.Id, SalesOrderStatus.Reserved);

        (await BalanceAsync(product.Id)).Reserved.ShouldBe(4);
        await worker.StopAsync(Ct);
    }
}
