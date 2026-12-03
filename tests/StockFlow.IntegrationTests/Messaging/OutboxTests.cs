using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Application.Products;
using StockFlow.Domain.Products;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Messaging;
using StockFlow.Infrastructure.Persistence;
using StockFlow.IntegrationTests.Api;
using StockFlow.IntegrationTests.Persistence;
using Testcontainers.RabbitMq;

namespace StockFlow.IntegrationTests.Messaging;

/// <summary>Every event received, in order, with the correlation id the consumer saw.</summary>
public sealed class ReceivedEvents
{
    private readonly ConcurrentQueue<(Guid EventId, string? CorrelationId)> _received = new();

    public IReadOnlyList<(Guid EventId, string? CorrelationId)> All => [.. _received];

    public void Add(Guid eventId, string? correlationId) => _received.Enqueue((eventId, correlationId));
}

public sealed class RecordingConsumer(ReceivedEvents received, CorrelationContext correlation) : IEventConsumer<SomethingHappened>
{
    public Task ConsumeAsync(SomethingHappened integrationEvent, CancellationToken cancellationToken)
    {
        received.Add(integrationEvent.EventId, correlation.CorrelationId);
        return Task.CompletedTask;
    }
}

/// <summary>Fails the first commit, after the events of the batch went out: a crash between publishing and marking.</summary>
public sealed class FailFirstCommit(Exception failure) : DbTransactionInterceptor
{
    private int _commits;

    public override ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default) =>
        Interlocked.Increment(ref _commits) == 1
            ? throw failure
            : ValueTask.FromResult(result);
}

/// <summary>The messages the Worker logged.</summary>
public sealed class LogRecorder : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<string> _messages = new();

    public bool Contains(string text) => _messages.Any(message => message.Contains(text, StringComparison.Ordinal));

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _messages.Enqueue(formatter(state, exception));

    public void Dispose()
    {
    }
}

/// <summary>Only one test listens to it. The queues of the other tests stay in the broker and would receive a shared event.</summary>
public sealed record SingleListenerEvent(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent
{
    public static string EventType => "test.single-listener";
}

public sealed class SingleListenerConsumer : IEventConsumer<SingleListenerEvent>
{
    public Task ConsumeAsync(SingleListenerEvent integrationEvent, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>An event the client refuses to send: its routing key is over the 255 bytes of AMQP.</summary>
public sealed record Unpublishable(Guid EventId, DateTimeOffset OccurredAt) : IIntegrationEvent
{
    public static string EventType { get; } = new('é', 200);
}

/// <summary>Adds an event to whatever the request saves, as a handler would.</summary>
internal sealed class UnitOfWorkWithEvent(StockFlowDbContext context, IEventOutbox outbox) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        // Not when the Api saves the test users, on startup.
        if (context.ChangeTracker.Entries<Product>().Any())
        {
            outbox.Add(SomethingHappened.New());
        }

        return context.SaveChangesAsync(cancellationToken);
    }
}

public sealed class OutboxTests(SqlServerFixture server, RabbitMqFixture broker) : IClassFixture<RabbitMqFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // A database per test: a publisher takes every pending event it finds.
    private readonly IsolatedDatabaseFixture _database = new(server);
    private readonly string _queue = $"outbox-{Guid.NewGuid():N}";
    private readonly ReceivedEvents _received = new();

    public ValueTask InitializeAsync() => _database.InitializeAsync();

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    /// <summary>The same services as the Worker, with short waits.</summary>
    private IHost BuildWorker(string? rabbitMq = null, Action<IServiceCollection>? configure = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(
        [
            new("ConnectionStrings:RabbitMQ", rabbitMq ?? broker.ConnectionString),
            new("ConnectionStrings:SqlServer", _database.ConnectionString),
        ]);

        builder.Services.AddSingleton(_received);
        builder.Services.AddSingleton(new RabbitMqOptions { ReconnectDelay = TimeSpan.FromMilliseconds(200) });
        builder.Services.AddSingleton(new OutboxOptions
        {
            PollingInterval = TimeSpan.FromMilliseconds(50),
            RetryDelay = TimeSpan.FromMilliseconds(200),
        });
        builder.Services.AddInfrastructure();
        builder.Services.AddEventConsumers();
        builder.Services.AddOutboxPublisher();
        builder.Services.AddEventConsumer<SomethingHappened, RecordingConsumer>(_queue);
        configure?.Invoke(builder.Services);
        return builder.Build();
    }

    private static IServiceCollection WithoutConsumers(IServiceCollection services)
    {
        services.Remove(services.Single(s => s.ImplementationType == typeof(EventConsumerService)));
        return services;
    }

    private static Product NewProduct(string sku) => Product.Create(Sku.Create(sku), "Parafuso", 1.25m, 7);

    /// <summary>Saves a product and an event in one use case, without any broker.</summary>
    private static async Task<SomethingHappened> SaveProductWithEventAsync(IHost host, string sku, string? correlationId = null)
    {
        await using var scope = host.Services.CreateCompanyScope();
        scope.ServiceProvider.GetRequiredService<CorrelationContext>().CorrelationId = correlationId;

        var integrationEvent = SomethingHappened.New();
        scope.ServiceProvider.GetRequiredService<IProductRepository>().Add(NewProduct(sku));
        scope.ServiceProvider.GetRequiredService<IEventOutbox>().Add(integrationEvent);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
        return integrationEvent;
    }

    private static async Task<OutboxResult> PublishPendingAsync(IHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().PublishPendingAsync(Ct);
    }

    private async Task<List<OutboxMessage>> ReadOutboxAsync()
    {
        await using var context = _database.CreateContext();
        return await context.OutboxMessages.AsNoTracking().OrderBy(m => m.Id).ToListAsync(Ct);
    }

    private async Task WaitUntilPublishedAsync()
    {
        await WaitUntilAsync(async () => (await ReadOutboxAsync()).TrueForAll(m => m.PublishedAt is not null));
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
    public async Task Add_ShouldSaveTheEventWithTheAggregate()
    {
        using var host = BuildWorker();

        var sent = await SaveProductWithEventAsync(host, "OUTBOX-1", "request-42");

        var message = (await ReadOutboxAsync()).ShouldHaveSingleItem();
        message.EventId.ShouldBe(sent.EventId);
        message.EventType.ShouldBe(SomethingHappened.EventType);
        message.OccurredAt.ShouldBe(sent.OccurredAt);
        message.CorrelationId.ShouldBe("request-42");
        message.TenantId.ShouldBe(TestCompanies.First);
        message.PublishedAt.ShouldBeNull();
        await using var context = _database.CreateContext();
        (await context.Products.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task FailedCommit_ShouldSaveNeitherTheAggregateNorTheEvent()
    {
        using var host = BuildWorker();
        var first = await SaveProductWithEventAsync(host, "OUTBOX-1");

        await Should.ThrowAsync<ConflictException>(() => SaveProductWithEventAsync(host, "OUTBOX-1"));

        (await ReadOutboxAsync()).ShouldHaveSingleItem().EventId.ShouldBe(first.EventId);
        await using var context = _database.CreateContext();
        (await context.Products.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task BrokerDownAtCommit_ShouldKeepTheEventAndDeliverItWhenTheBrokerComesUp()
    {
        var port = GetFreePort();
        using var logs = new LogRecorder();
        using var host = BuildWorker($"amqp://late:late@127.0.0.1:{port}/", services => services.AddLogging(logging => logging.AddProvider(logs)));
        await host.StartAsync(Ct);

        var sent = await SaveProductWithEventAsync(host, "OUTBOX-1");

        // The publisher tried and failed.
        await WaitUntilAsync(() => Task.FromResult(logs.Contains("could not be published")));
        (await ReadOutboxAsync()).ShouldHaveSingleItem().PublishedAt.ShouldBeNull();

        await using var lateBroker = new RabbitMqBuilder("rabbitmq:4-management")
            .WithUsername("late")
            .WithPassword("late")
            .WithPortBinding(port, 5672)
            .Build();
        await lateBroker.StartAsync(Ct);

        await WaitUntilAsync(() => Task.FromResult(_received.All.Count > 0));
        _received.All.ShouldHaveSingleItem().EventId.ShouldBe(sent.EventId);
        await WaitUntilPublishedAsync();
        await host.StopAsync(Ct);
    }

    [Fact]
    public async Task EventSavedBeforeTheQueueExists_ShouldReachTheConsumer()
    {
        // Only the publisher runs, so nobody but it can create the queue.
        using (var publisherOnly = BuildWorker(configure: services => WithoutConsumers(services)))
        {
            await SaveProductWithEventAsync(publisherOnly, "OUTBOX-1");
            await publisherOnly.StartAsync(Ct);
            await WaitUntilPublishedAsync();
            await publisherOnly.StopAsync(Ct);
        }

        (await broker.CountAsync(_queue, Ct)).ShouldBe(1u);
    }

    /// <param name="transient">EF Core repeats the batch by itself after a transient error. After any other, the service does.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CrashBetweenPublishingAndMarking_ShouldRepeatTheEventInsteadOfLosingIt(bool transient)
    {
        // One instance for every context: a new one each time would fail every commit.
        var failFirstCommit = new FailFirstCommit(transient ? new TimeoutException("Planned crash.") : new InvalidOperationException("Planned crash."));
        // Without the consumer, which would ignore the repeated event, both copies stay in the queue.
        using var host = BuildWorker(configure: services => WithoutConsumers(services)
            .ConfigureDbContext<StockFlowDbContext>(options => options.AddInterceptors(failFirstCommit)));
        using var api = BuildWorker();
        await SaveProductWithEventAsync(api, "OUTBOX-1");

        await host.StartAsync(Ct);

        await WaitUntilPublishedAsync();
        await host.StopAsync(Ct);
        (await broker.CountAsync(_queue, Ct)).ShouldBe(2u);
    }

    [Fact]
    public async Task FailureInTheMiddleOfABatch_ShouldMarkOnlyTheEventsAlreadyConfirmed()
    {
        using var host = BuildWorker();
        await using (var scope = host.Services.CreateCompanyScope())
        {
            var outbox = scope.ServiceProvider.GetRequiredService<IEventOutbox>();
            outbox.Add(SomethingHappened.New());
            outbox.Add(new Unpublishable(Guid.CreateVersion7(), DateTimeOffset.UtcNow));
            outbox.Add(SomethingHappened.New());
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
        }

        (await PublishPendingAsync(host)).ShouldBe(OutboxResult.Failed);

        (await ReadOutboxAsync()).Select(m => m.PublishedAt is not null).ShouldBe([true, false, false]);
        (await broker.CountAsync(_queue, Ct)).ShouldBe(1u);
    }

    [Fact]
    public async Task EventThatNoQueueReceives_ShouldStayPendingWhenItHasAConsumer()
    {
        var queue = $"{_queue}-single";
        using var host = BuildWorker(configure: services =>
            services.AddEventConsumer<SingleListenerEvent, SingleListenerConsumer>(queue));
        await SaveEventAsync();
        (await PublishPendingAsync(host)).ShouldBe(OutboxResult.Done);
        await broker.DeleteQueueAsync(queue, Ct);
        await SaveEventAsync();

        // The broker also confirms what it discards, so a plain confirmation is not enough.
        (await PublishPendingAsync(host)).ShouldBe(OutboxResult.Failed);

        (await ReadOutboxAsync()).Select(m => m.PublishedAt is not null).ShouldBe([true, false]);

        async Task SaveEventAsync()
        {
            await using var scope = host.Services.CreateCompanyScope();
            scope.ServiceProvider.GetRequiredService<IEventOutbox>().Add(new SingleListenerEvent(Guid.CreateVersion7(), DateTimeOffset.UtcNow));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
        }
    }

    [Fact]
    public async Task TwoPublishers_ShouldNotSendTheSameEventTwice()
    {
        const int count = 200;
        // Without the consumers, which would ignore a repeated event, every copy stays in the queue.
        using var first = BuildWorker(configure: services => WithoutConsumers(services));
        using var second = BuildWorker(configure: services => WithoutConsumers(services));
        await using (var scope = first.Services.CreateCompanyScope())
        {
            var outbox = scope.ServiceProvider.GetRequiredService<IEventOutbox>();
            for (var i = 0; i < count; i++)
            {
                outbox.Add(SomethingHappened.New());
            }

            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
        }

        await Task.WhenAll(first.StartAsync(Ct), second.StartAsync(Ct));
        await WaitUntilPublishedAsync();
        await Task.WhenAll(first.StopAsync(Ct), second.StopAsync(Ct));

        (await broker.CountAsync(_queue, Ct)).ShouldBe((uint)count);
    }

    [Fact]
    public async Task OnePublisher_ShouldSendInTheOrderTheEventsWereSaved()
    {
        using var host = BuildWorker();
        var sent = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            sent.Add((await SaveProductWithEventAsync(host, $"OUTBOX-{i}")).EventId);
        }

        await host.StartAsync(Ct);

        await WaitUntilAsync(() => Task.FromResult(_received.All.Count >= sent.Count));
        _received.All.Select(e => e.EventId).ShouldBe(sent);
        await host.StopAsync(Ct);
    }

    [Fact]
    public async Task CorrelationId_ShouldGoFromTheRequestToTheConsumer()
    {
        await using var api = new ApiFactory(_database.ConnectionString);
        await using var apiWithEvent = api.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped<IUnitOfWork, UnitOfWorkWithEvent>()));
        using var client = apiWithEvent.CreateClientAs(UserRole.Manager);
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "request-42");
        var product = new { Sku = "OUTBOX-1", Name = "Parafuso", UnitCost = 1.25m, LeadTimeDays = 7 };
        (await client.PostAsJsonAsync("/api/products", product, Ct)).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var worker = BuildWorker();
        await worker.StartAsync(Ct);

        await WaitUntilAsync(() => Task.FromResult(_received.All.Count > 0));
        _received.All.ShouldHaveSingleItem().CorrelationId.ShouldBe("request-42");
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task Cleanup_ShouldDeleteOnlyWhatIsPastTheRetention()
    {
        var now = DateTimeOffset.UtcNow;
        // More than one batch.
        var old = Enumerable.Range(0, 1001).Select(_ => NewMessage(now.AddDays(-30), publishedAt: now.AddDays(-8))).ToList();
        var recent = NewMessage(now.AddDays(-30), publishedAt: now.AddDays(-6));
        var pending = NewMessage(now.AddDays(-30), publishedAt: null);
        await using (var context = _database.CreateContext())
        {
            context.OutboxMessages.AddRange([.. old, recent, pending]);
            context.ProcessedMessages.AddRange(
                new ProcessedMessage("stock", old[0].EventId, now.AddDays(-31)),
                new ProcessedMessage("stock", recent.EventId, now.AddDays(-29)));
            await context.SaveChangesAsync(Ct);
        }

        using var host = BuildWorker();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().DeleteOldAsync(Ct);
        }

        (await ReadOutboxAsync()).Select(m => m.EventId).ShouldBe([recent.EventId, pending.EventId]);
        await using var check = _database.CreateContext();
        (await check.ProcessedMessages.Select(m => m.EventId).ToListAsync(Ct)).ShouldBe([recent.EventId]);
    }

    private static OutboxMessage NewMessage(DateTimeOffset occurredAt, DateTimeOffset? publishedAt)
    {
        var message = OutboxMessage.From(new SomethingHappened(Guid.CreateVersion7(), occurredAt, "Parafuso"), TestCompanies.First, correlationId: null);
        if (publishedAt is { } date)
        {
            message.MarkAsPublished(date);
        }

        return message;
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
