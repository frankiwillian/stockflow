using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Infrastructure.Messaging;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Messaging;

/// <summary>The whole path: the Api saves, and the Worker's consumers reserve through a real RabbitMQ and SQL Server.</summary>
public sealed class StockReservationFlowTests(IsolatedDatabaseFixture database, RabbitMqFixture broker)
    : WorkerFlowTestBase(database, broker)
{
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
        (await Broker.CountAsync(RabbitMqTopology.DeadLetterQueue(ReservationConsumers.CreatedOrderQueue), Ct)).ShouldBe(0u);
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

        await using var scope = Services.CreateCompanyScope();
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

        await using (var context = Database.CreateContext())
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
