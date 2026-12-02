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

/// <summary>The real Api and a host with the same consumers as the Worker, on a real RabbitMQ and SQL Server.</summary>
public abstract class WorkerFlowTestBase(IsolatedDatabaseFixture database, RabbitMqFixture broker)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>, IClassFixture<RabbitMqFixture>
{
    protected IsolatedDatabaseFixture Database { get; } = database;

    protected RabbitMqFixture Broker { get; } = broker;

    private sealed class WorkerUser : ICurrentUser
    {
        public string Name => "system";
    }

    protected async Task<IHost> StartWorkerAsync()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(
        [
            new("ConnectionStrings:RabbitMQ", Broker.ConnectionString),
            new("ConnectionStrings:SqlServer", Database.ConnectionString),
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
        builder.Services.AddPurchasingConsumers();
        builder.Services.AddEventConsumers();
        builder.Services.AddOutboxPublisher();
        var host = builder.Build();
        await host.StartAsync(Ct);
        return host;
    }

    protected async Task ReceiveAsync(Guid productId, int quantity, StockMovementType type = StockMovementType.Inbound) =>
        (await Client.PostAsJsonAsync(
            $"/api/products/{productId}/stock/movements",
            new RegisterMovementRequest { Type = type, Quantity = quantity, Reason = "Teste" },
            Json,
            Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);

    protected async Task<SalesOrderResponse> CreateOrderAsync(Guid productId, int quantity)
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

    protected async Task CancelAsync(Guid orderId) =>
        (await Client.PostAsync($"/api/sales-orders/{orderId}/cancel", content: null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

    protected async Task<SalesOrderResponse> GetOrderAsync(Guid id) =>
        (await Client.GetFromJsonAsync<SalesOrderResponse>($"/api/sales-orders/{id}", Json, Ct))!;

    protected async Task<StockBalanceResponse> BalanceAsync(Guid productId) =>
        (await Client.GetFromJsonAsync<StockBalanceResponse>($"/api/products/{productId}/stock", Json, Ct))!;

    protected async Task<SalesOrderResponse> WaitForStatusAsync(Guid id, SalesOrderStatus status)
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
    protected async Task WaitUntilSettledAsync()
    {
        await using var context = Database.CreateContext();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (await context.OutboxMessages.AnyAsync(
            m => m.PublishedAt == null || !context.ProcessedMessages.Any(p => p.EventId == m.EventId), Ct))
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue("Some event was not handled.");
            await Task.Delay(50, Ct);
        }
    }
}
