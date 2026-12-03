using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using Hangfire;
using Hangfire.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StockFlow.Api.Auth;
using StockFlow.Api.Jobs;
using StockFlow.Application;
using StockFlow.Application.Common;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Abc;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Jobs;
using StockFlow.IntegrationTests.Api;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Jobs;

/// <summary>The real Api and a host with the same job server as the Worker. There is no broker: the jobs do not need it.</summary>
public sealed partial class JobServerTests(IsolatedDatabaseFixture database)
    : ApiTestBase(database.ConnectionString), IClassFixture<IsolatedDatabaseFixture>
{
    private sealed class WorkerUser : ICurrentUser
    {
        public string Name => "system";
    }

    private static async Task<IHost> StartWorkerAsync(string connectionString, ILoggerProvider? logs = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection([new("ConnectionStrings:SqlServer", connectionString)]);
        builder.Services.AddApplication();
        builder.Services.AddInfrastructure();
        builder.Services.AddSingleton<ICurrentUser, WorkerUser>();
        builder.Services.AddJobServer();
        if (logs is not null)
        {
            builder.Logging.AddProvider(logs);
        }

        var host = builder.Build();
        await host.StartAsync(Ct);
        return host;
    }

    private sealed class RecordingLogs : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue(formatter(state, exception));

        public void Dispose()
        {
        }
    }

    private static async Task<T> WaitForAsync<T>(Func<Task<T?>> read, string message)
        where T : class
    {
        for (var deadline = DateTime.UtcNow.AddSeconds(60); DateTime.UtcNow < deadline; await Task.Delay(100, Ct))
        {
            if (await read() is { } value)
            {
                return value;
            }
        }

        throw new TimeoutException(message);
    }

    private static Task<RecurringJobDto> WaitForScheduleAsync(IHost worker) => WaitForAsync(
        () =>
        {
            using var connection = worker.Services.GetRequiredService<JobStorage>().GetConnection();
            return Task.FromResult(connection.GetRecurringJobs().SingleOrDefault(job => !job.Removed));
        },
        "The job was not scheduled.");

    [GeneratedRegex("""<meta name="csrf-token" content="(?<token>[^"]+)""")]
    private static partial Regex CsrfToken();

    /// <summary>What "Trigger now" does in the dashboard.</summary>
    private async Task<HttpStatusCode> TriggerFromTheDashboardAsync(bool withToken = true)
    {
        using var dashboard = CreateAnonymousClient();
        dashboard.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{JobsDashboardAccess.TestUserName}:{InitialUsers.TestPassword}")));
        var page = await dashboard.GetStringAsync("/jobs/recurring", Ct);
        page.ShouldContain(JobNames.NightlyRecalculation);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/jobs/recurring/trigger")
        {
            Content = new FormUrlEncodedContent([new("jobs[]", JobNames.NightlyRecalculation)]),
        };
        if (withToken)
        {
            request.Headers.Add("RequestVerificationToken", WebUtility.HtmlDecode(CsrfToken().Match(page).Groups["token"].Value));
        }

        return (await dashboard.SendAsync(request, Ct)).StatusCode;
    }

    private Task<PagedResult<PurchaseSuggestionResponse>> ListSuggestionsAsync() =>
        Client.GetFromJsonAsync<PagedResult<PurchaseSuggestionResponse>>("/api/purchase-suggestions", Json, Ct)!;

    [Fact]
    public async Task JobTriggeredFromTheDashboard_ShouldRecalculateEveryCompanyEvenIfOneFails()
    {
        // A product that never had stock, so no event will ever suggest it.
        var product = await CreateProductAsync(
            NewProduct() with { UnitCost = 20m, LeadTimeDays = 9, PackMultiple = 12, ManualDailyDemand = 10m });
        var broken = await CreateCompanyThatCannotBeReadAsync();
        using var logs = new RecordingLogs();
        using var worker = await StartWorkerAsync(database.ConnectionString, logs);
        var schedule = await WaitForScheduleAsync(worker);
        (schedule.Id, schedule.Cron, schedule.TimeZoneId).ShouldBe((JobNames.NightlyRecalculation, "0 5 * * *", "UTC"));
        var before = (await Client.GetFromJsonAsync<PagedResult<ReplenishmentResponse>>("/api/replenishment", Json, Ct))!;
        before.Items.ShouldHaveSingleItem().AbcClass.ShouldBeNull();

        (await TriggerFromTheDashboardAsync()).ShouldBe(HttpStatusCode.NoContent);

        var suggestion = await WaitForAsync(
            async () => (await ListSuggestionsAsync()).Items.SingleOrDefault(), "The purchase was not suggested.");
        (suggestion.ProductId, suggestion.Available, suggestion.Quantity).ShouldBe((product.Id, 0, 276));
        var after = (await Client.GetFromJsonAsync<PagedResult<ReplenishmentResponse>>("/api/replenishment", Json, Ct))!.Items.ShouldHaveSingleItem();
        after.AbcClass.ShouldBe(AbcClass.C);
        after.AbcCalculatedAt.ShouldNotBeNull();

        // The broken company waits for another attempt, and the others are done.
        var monitoring = worker.Services.GetRequiredService<JobStorage>().GetMonitoringApi();
        var retry = await WaitForAsync(
            () => Task.FromResult(monitoring.ScheduledJobs(0, 10).Select(job => job.Value).SingleOrDefault()), "The failure is not waiting.");
        retry.Job.Args[0].ShouldBe(broken);
        await WaitForAsync(() => Task.FromResult(monitoring.SucceededListCount() >= 3 ? monitoring : null), "Some company was not recalculated.");
        logs.Messages.ShouldContain(message =>
            message.StartsWith($"Recalculated company {TestCompanies.First}: 1 products and 1 new purchase suggestions in "));
        logs.Messages.ShouldContain(message =>
            message.StartsWith($"Recalculated company {TestCompanies.Second}: 0 products and 0 new purchase suggestions in "));
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task Trigger_WithoutTheTokenOfThePage_ShouldBeRefused()
    {
        using var worker = await StartWorkerAsync(database.ConnectionString);
        await WaitForScheduleAsync(worker);

        (await TriggerFromTheDashboardAsync(withToken: false)).ShouldBe(HttpStatusCode.Forbidden);

        await worker.StopAsync(Ct);
    }

    // In Development the Api creates the database, and the Worker may be up before it.
    [Fact]
    public async Task WorkerStartedBeforeTheDatabase_ShouldWaitAndThenSchedule()
    {
        var connectionString = new SqlConnectionStringBuilder(database.ConnectionString)
        {
            InitialCatalog = $"StockFlow-{Guid.NewGuid():N}",
        }.ConnectionString;
        using var worker = await StartWorkerAsync(connectionString);
        await Task.Delay(TimeSpan.FromSeconds(1), Ct);

        await using (var context = TestCompanies.CreateContext(connectionString))
        {
            await context.Database.MigrateAsync(Ct);
        }

        (await WaitForScheduleAsync(worker)).Id.ShouldBe(JobNames.NightlyRecalculation);
        await worker.StopAsync(Ct);
    }

    [Fact]
    public async Task Migrations_ShouldGoBackAndForth()
    {
        var connectionString = new SqlConnectionStringBuilder(database.ConnectionString)
        {
            InitialCatalog = $"StockFlow-{Guid.NewGuid():N}",
        }.ConnectionString;
        await using var context = TestCompanies.CreateContext(connectionString);
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(targetMigration: null, Ct);
        (await CountTablesAsync()).ShouldBeGreaterThan(5);
        await migrator.MigrateAsync("AddProductIndicators", Ct);
        (await CountTablesAsync()).ShouldBe(0);
        await migrator.MigrateAsync("AddCompanies", Ct);
        await migrator.MigrateAsync(targetMigration: null, Ct);
        (await CountTablesAsync()).ShouldBeGreaterThan(5);

        Task<int> CountTablesAsync() => context.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS Value FROM sys.tables WHERE schema_id = SCHEMA_ID({JobsServiceCollectionExtensions.SchemaName})")
            .SingleAsync(Ct);
    }

    /// <summary>It has a product with a SKU that the domain refuses.</summary>
    private async Task<Guid> CreateCompanyThatCannotBeReadAsync()
    {
        var companyId = Guid.CreateVersion7();
        var productId = Guid.CreateVersion7();
        await using var context = database.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO Companies (Id, Name, CreatedAt, LastSalesOrderNumber) VALUES ({companyId}, N'Empresa 3', SYSUTCDATETIME(), 0);
            INSERT INTO Products (Id, TenantId, Sku, Name, UnitCost, LeadTimeDays, ServiceLevelPercentage, PackMultiple)
            VALUES ({productId}, {companyId}, 'x', N'Parafuso', 1, 7, 95, 1);
            INSERT INTO StockItems (Id, TenantId, ProductId, OnHand, Reserved) VALUES ({Guid.CreateVersion7()}, {companyId}, {productId}, 0, 0);
            """,
            Ct);
        return companyId;
    }
}
