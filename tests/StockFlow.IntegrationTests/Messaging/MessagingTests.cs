using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Products;
using StockFlow.Domain.Products;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Messaging;
using StockFlow.Infrastructure.Persistence;
using StockFlow.IntegrationTests.Persistence;
using Testcontainers.RabbitMq;

namespace StockFlow.IntegrationTests.Messaging;

public sealed record SomethingHappened(Guid EventId, DateTimeOffset OccurredAt, string Name) : IIntegrationEvent
{
    public static string EventType => "test.something-happened";

    public static SomethingHappened New() => new(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "Parafuso");
}

/// <summary>What the consumers received, and how many times each one should fail first.</summary>
public sealed class Inbox
{
    private readonly ConcurrentDictionary<string, int> _attempts = new();

    private readonly ConcurrentDictionary<string, TaskCompletionSource<SomethingHappened>> _consumed = new();

    public int FailuresBeforeSuccess { get; init; }

    /// <summary>Keeps the consumer busy, ignoring cancellation, until the test completes it.</summary>
    public Task Hold { get; init; } = Task.CompletedTask;

    public ConcurrentQueue<DateTimeOffset> AttemptTimes { get; } = new();

    public ConcurrentQueue<Guid> Received { get; } = new();

    public int Attempts(string consumer) => _attempts.GetValueOrDefault(consumer);

    public Task<SomethingHappened> ConsumedBy(string consumer) =>
        Source(consumer).Task.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

    public void Receive(string consumer, SomethingHappened integrationEvent)
    {
        AttemptTimes.Enqueue(DateTimeOffset.UtcNow);
        Received.Enqueue(integrationEvent.EventId);
        var attempt = _attempts.AddOrUpdate(consumer, 1, (_, count) => count + 1);
        if (attempt <= FailuresBeforeSuccess)
        {
            throw new InvalidOperationException("Planned failure.");
        }

        Source(consumer).TrySetResult(integrationEvent);
    }

    private TaskCompletionSource<SomethingHappened> Source(string consumer) =>
        _consumed.GetOrAdd(consumer, _ => new TaskCompletionSource<SomethingHappened>(TaskCreationOptions.RunContinuationsAsynchronously));
}

public sealed class FirstConsumer(Inbox inbox) : IEventConsumer<SomethingHappened>
{
    public async Task ConsumeAsync(SomethingHappened integrationEvent, CancellationToken cancellationToken)
    {
        inbox.Receive(nameof(FirstConsumer), integrationEvent);
        await inbox.Hold;
    }
}

public sealed class SecondConsumer(Inbox inbox) : IEventConsumer<SomethingHappened>
{
    public Task ConsumeAsync(SomethingHappened integrationEvent, CancellationToken cancellationToken)
    {
        inbox.Receive(nameof(SecondConsumer), integrationEvent);
        return Task.CompletedTask;
    }
}

/// <summary>Holds the consumers until all the expected ones have arrived.</summary>
public sealed class Gate(int expected)
{
    private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _arrived;

    public int Arrived => Volatile.Read(ref _arrived);

    public Task ArriveAsync()
    {
        if (Interlocked.Increment(ref _arrived) >= expected)
        {
            _open.TrySetResult();
        }

        return _open.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}

/// <summary>Not idempotent by itself: each time it runs, there is one more product with the name of the event.</summary>
public sealed class ProductCreator(IProductRepository products, Gate gate) : IEventConsumer<SomethingHappened>
{
    public async Task ConsumeAsync(SomethingHappened integrationEvent, CancellationToken cancellationToken)
    {
        products.Add(Product.Create(Sku.Create($"MSG-{Guid.NewGuid():N}"[..20]), integrationEvent.EventId.ToString(), 1.25m, 7));
        await gate.ArriveAsync();
    }
}

/// <summary>Fails one save, counted among all the contexts of the host.</summary>
public sealed class FailSave(int number) : SaveChangesInterceptor
{
    private int _saves;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default) =>
        Interlocked.Increment(ref _saves) == number
            ? throw new InvalidOperationException("Planned failure.")
            : ValueTask.FromResult(result);
}

public sealed class MessagingTests(SqlServerFixture database, RabbitMqFixture broker) : IClassFixture<RabbitMqFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Each test has its own queues, so leftovers of one never reach another.
    private readonly string _queue = $"test-{Guid.NewGuid():N}";

    private IHost BuildHost(string connectionString, Inbox inbox, Action<IServiceCollection> addConsumers)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(
        [
            new("ConnectionStrings:RabbitMQ", connectionString),
            new("ConnectionStrings:SqlServer", database.ConnectionString),
        ]);

        builder.Services.AddSingleton(inbox);
        builder.Services.AddSingleton(new RabbitMqOptions
        {
            RetryDelays = [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200)],
            ReconnectDelay = TimeSpan.FromMilliseconds(200),
        });
        builder.Services.AddInfrastructure();
        builder.Services.AddEventConsumers();
        addConsumers(builder.Services);
        return builder.Build();
    }

    private async Task<IHost> StartHostAsync(Inbox inbox)
    {
        var host = BuildHost(broker.ConnectionString, inbox, services =>
            services.AddEventConsumer<SomethingHappened, FirstConsumer>(_queue));
        await host.StartAsync(Ct);
        await broker.WaitForConsumerAsync(_queue, Ct);
        return host;
    }

    private static Task PublishAsync(IHost host, SomethingHappened integrationEvent, string? correlationId = null) =>
        host.Services.GetRequiredService<RabbitMqEventPublisher>().PublishAsync(OutboxMessage.From(integrationEvent, TestCompanies.First, correlationId), Ct);

    [Fact]
    public async Task Publish_ShouldDeliverTheEventToTheConsumer()
    {
        var inbox = new Inbox();
        using var host = await StartHostAsync(inbox);
        var sent = SomethingHappened.New();

        await PublishAsync(host, sent);

        (await inbox.ConsumedBy(nameof(FirstConsumer))).ShouldBe(sent);
        await host.StopAsync(Ct);
        (await broker.CountAsync(_queue, Ct)).ShouldBe(0u);
    }

    [Fact]
    public async Task Event_DeliveredTwice_ShouldBeConsumedOnce()
    {
        var inbox = new Inbox();
        using var host = await StartHostAsync(inbox);
        var repeated = SomethingHappened.New();
        var last = SomethingHappened.New();

        await PublishAsync(host, repeated);
        await PublishAsync(host, repeated);
        await PublishAsync(host, last);

        // The queue is handled in order, so the repeated event is settled when the last one arrives.
        await WaitUntilAsync(() => Task.FromResult(inbox.Attempts(nameof(FirstConsumer)) >= 2));

        await host.StopAsync(Ct);
        inbox.Received.ShouldBe([repeated.EventId, last.EventId]);
        (await broker.CountAsync(_queue, Ct)).ShouldBe(0u);
    }

    /// <param name="failedSave">The second one only exists if the effect and the mark are saved apart.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task FailedSave_ShouldKeepTheEffectAndTheMarkTogether(int failedSave)
    {
        var failSave = new FailSave(failedSave);
        using var host = BuildHost(broker.ConnectionString, new Inbox(), services => services
            .AddSingleton(new Gate(expected: 1))
            .ConfigureDbContext<StockFlowDbContext>(options => options.AddInterceptors(failSave))
            .AddEventConsumer<SomethingHappened, ProductCreator>(_queue));
        await host.StartAsync(Ct);
        await broker.WaitForConsumerAsync(_queue, Ct);
        var sent = SomethingHappened.New();

        await PublishAsync(host, sent);

        await WaitUntilAsync(async () => await CountMarksAsync(sent) == 1);
        await host.StopAsync(Ct);
        (await CountProductsAsync(sent)).ShouldBe(1);
    }

    [Fact]
    public async Task SameEvent_HandledByTwoWorkersAtOnce_ShouldTakeEffectOnce()
    {
        // Two listeners get one copy each, and the gate only opens when both are past the check
        // for a repeated event.
        var gate = new Gate(expected: 2);
        using var first = BuildProductCreator();
        using var second = BuildProductCreator();
        await Task.WhenAll(first.StartAsync(Ct), second.StartAsync(Ct));
        await broker.WaitForConsumerAsync(_queue, Ct, count: 2);
        var sent = SomethingHappened.New();

        await PublishAsync(first, sent);
        await PublishAsync(first, sent);

        await WaitUntilAsync(async () => await CountMarksAsync(sent) == 1);
        await Task.WhenAll(first.StopAsync(Ct), second.StopAsync(Ct));
        gate.Arrived.ShouldBe(2);
        (await CountProductsAsync(sent)).ShouldBe(1);

        IHost BuildProductCreator() => BuildHost(broker.ConnectionString, new Inbox(), services => services
            .AddSingleton(gate)
            .AddEventConsumer<SomethingHappened, ProductCreator>(_queue));
    }

    private async Task<int> CountMarksAsync(SomethingHappened integrationEvent)
    {
        await using var context = database.CreateContext();
        return await context.ProcessedMessages.CountAsync(m => m.EventId == integrationEvent.EventId && m.Consumer == _queue, Ct);
    }

    private async Task<int> CountProductsAsync(SomethingHappened integrationEvent)
    {
        await using var context = database.CreateContext();
        var name = integrationEvent.EventId.ToString();
        return await context.Products.CountAsync(p => p.Name == name, Ct);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!await condition())
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue("The condition was not met in time.");
            await Task.Delay(50, Ct);
        }
    }

    [Fact]
    public async Task Publish_WithTwoConsumers_ShouldDeliverToBoth()
    {
        var inbox = new Inbox();
        var secondQueue = $"{_queue}-second";
        using var host = BuildHost(broker.ConnectionString, inbox, services => services
            .AddEventConsumer<SomethingHappened, FirstConsumer>(_queue)
            .AddEventConsumer<SomethingHappened, SecondConsumer>(secondQueue));
        await host.StartAsync(Ct);
        await broker.WaitForConsumerAsync(_queue, Ct);
        await broker.WaitForConsumerAsync(secondQueue, Ct);
        var sent = SomethingHappened.New();

        await PublishAsync(host, sent);

        (await inbox.ConsumedBy(nameof(FirstConsumer))).ShouldBe(sent);
        (await inbox.ConsumedBy(nameof(SecondConsumer))).ShouldBe(sent);
        await host.StopAsync(Ct);
    }

    [Fact]
    public async Task Consumer_ThatFailsAndThenWorks_ShouldBeRetriedUntilItWorks()
    {
        var inbox = new Inbox { FailuresBeforeSuccess = 2 };
        using var host = await StartHostAsync(inbox);
        var sent = SomethingHappened.New();

        await PublishAsync(host, sent);

        (await inbox.ConsumedBy(nameof(FirstConsumer))).ShouldBe(sent);
        inbox.Attempts(nameof(FirstConsumer)).ShouldBe(3);

        // The broker held the message for each delay. The margin covers the precision of its timer.
        var times = inbox.AttemptTimes.ToArray();
        (times[1] - times[0]).ShouldBeGreaterThan(TimeSpan.FromMilliseconds(90));
        (times[2] - times[1]).ShouldBeGreaterThan(TimeSpan.FromMilliseconds(190));
        await host.StopAsync(Ct);
        (await broker.CountAsync(RabbitMqTopology.DeadLetterQueue(_queue), Ct)).ShouldBe(0u);
    }

    [Fact]
    public async Task Consumer_ThatAlwaysFails_ShouldSendTheMessageToTheDeadLetterQueue()
    {
        var inbox = new Inbox { FailuresBeforeSuccess = int.MaxValue };
        using var host = await StartHostAsync(inbox);
        var sent = SomethingHappened.New();

        await PublishAsync(host, sent, correlationId: "request-42");

        var dead = await broker.TakeAsync(RabbitMqTopology.DeadLetterQueue(_queue), Ct);
        inbox.Attempts(nameof(FirstConsumer)).ShouldBe(3); // the first one and two retries
        EventSerializer.Deserialize<SomethingHappened>(dead.Body.Span).ShouldBe(sent);
        dead.BasicProperties.MessageId.ShouldBe(sent.EventId.ToString());
        dead.BasicProperties.Type.ShouldBe(SomethingHappened.EventType);
        dead.BasicProperties.CorrelationId.ShouldBe("request-42");
        var tenant = dead.BasicProperties.Headers!["x-stockflow-tenant"].ShouldBeOfType<byte[]>();
        Encoding.UTF8.GetString(tenant).ShouldBe(TestCompanies.First.ToString());
        var error = dead.BasicProperties.Headers!["x-stockflow-error"].ShouldBeOfType<byte[]>();
        Encoding.UTF8.GetString(error).ShouldBe(nameof(InvalidOperationException));

        // Moved back by hand, it gets every attempt again.
        dead.BasicProperties.Headers["x-stockflow-retries"].ShouldBe(0);
        await host.StopAsync(Ct);
    }

    [Fact]
    public async Task Message_ThatCannotBeRead_ShouldGoStraightToTheDeadLetterQueue()
    {
        var inbox = new Inbox();
        using var host = await StartHostAsync(inbox);

        await broker.SendRawAsync(_queue, "not json"u8.ToArray(), TestCompanies.First.ToString(), Ct);

        var dead = await broker.TakeAsync(RabbitMqTopology.DeadLetterQueue(_queue), Ct);
        Encoding.UTF8.GetString(dead.Body.Span).ShouldBe("not json");
        inbox.Attempts(nameof(FirstConsumer)).ShouldBe(0);

        // The consumer is still alive.
        var sent = SomethingHappened.New();
        await PublishAsync(host, sent);
        (await inbox.ConsumedBy(nameof(FirstConsumer))).ShouldBe(sent);
        await host.StopAsync(Ct);
    }

    // Guessing the company could change the data of the wrong one.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-id")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Message_WithoutAValidCompany_ShouldGoStraightToTheDeadLetterQueue(string? tenant)
    {
        var inbox = new Inbox();
        using var host = await StartHostAsync(inbox);

        await broker.SendRawAsync(_queue, EventSerializer.Serialize(SomethingHappened.New()), tenant, Ct);

        var dead = await broker.TakeAsync(RabbitMqTopology.DeadLetterQueue(_queue), Ct);
        var error = dead.BasicProperties.Headers!["x-stockflow-error"].ShouldBeOfType<byte[]>();
        Encoding.UTF8.GetString(error).ShouldBe(nameof(UnreadableEventException));
        inbox.Attempts(nameof(FirstConsumer)).ShouldBe(0);
        await host.StopAsync(Ct);
    }

    [Fact]
    public async Task Stop_WithAConsumerAtWork_ShouldLetItFinishAndNotRepeatTheMessage()
    {
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inbox = new Inbox { Hold = hold.Task };
        using var host = await StartHostAsync(inbox);
        await PublishAsync(host, SomethingHappened.New());
        await inbox.ConsumedBy(nameof(FirstConsumer));

        // Waiting behind the first one: it must stay in the queue, untouched.
        await PublishAsync(host, SomethingHappened.New());

        var stopping = host.StopAsync(Ct);
        await Task.Delay(300, Ct);
        hold.SetResult();
        await stopping;

        inbox.Attempts(nameof(FirstConsumer)).ShouldBe(1);
        (await broker.CountAsync(_queue, Ct)).ShouldBe(1u);
    }

    [Fact]
    public async Task LostConnection_ShouldReconnectAndKeepConsuming()
    {
        var inbox = new Inbox();
        using var host = await StartHostAsync(inbox);
        var before = await host.Services.GetRequiredKeyedService<RabbitMqConnection>(RabbitMqConnection.Consuming).GetAsync(Ct);

        await broker.DropConnectionsAsync(Ct);
        while (before.IsOpen)
        {
            await Task.Delay(20, Ct);
        }

        // The queue keeps the events of a consumer that is away, so there is no need to wait for it.
        var sent = SomethingHappened.New();
        await PublishWhenPossibleAsync(host, sent);
        (await inbox.ConsumedBy(nameof(FirstConsumer))).ShouldBe(sent);
        await host.StopAsync(Ct);
    }

    [Fact]
    public async Task Host_StartedBeforeTheBroker_ShouldConnectWhenItComesUp()
    {
        var port = GetFreePort();
        var inbox = new Inbox();
        using var host = BuildHost($"amqp://late:late@127.0.0.1:{port}/", inbox, services =>
            services.AddEventConsumer<SomethingHappened, FirstConsumer>(_queue));
        await host.StartAsync(Ct);

        // With the broker down, the caller must know that the event did not go out.
        await Should.ThrowAsync<RabbitMQ.Client.Exceptions.BrokerUnreachableException>(
            () => PublishAsync(host, SomethingHappened.New()));

        await using var lateBroker = new RabbitMqBuilder("rabbitmq:4-management")
            .WithUsername("late")
            .WithPassword("late")
            .WithPortBinding(port, 5672)
            .Build();
        await lateBroker.StartAsync(Ct);

        await using var connection = await new ConnectionFactory { Uri = new Uri(lateBroker.GetConnectionString()) }
            .CreateConnectionAsync(Ct);
        await RabbitMqFixture.WaitForConsumerAsync(connection, _queue, Ct);

        var sent = SomethingHappened.New();
        await PublishAsync(host, sent);
        (await inbox.ConsumedBy(nameof(FirstConsumer))).ShouldBe(sent);
        await host.StopAsync(Ct);
    }

    /// <summary>Right after a drop, the publisher may still hold a connection that is closing.</summary>
    private static async Task PublishWhenPossibleAsync(IHost host, SomethingHappened integrationEvent)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await PublishAsync(host, integrationEvent);
                return;
            }
            catch (Exception) when (attempt < 20)
            {
                await Task.Delay(200, Ct);
            }
        }
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
