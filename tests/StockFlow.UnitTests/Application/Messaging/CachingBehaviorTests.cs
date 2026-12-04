using StockFlow.Application.Common;
using StockFlow.Application.Common.Behaviors;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Demo;
using StockFlow.Application.Products;
using StockFlow.Application.Reports;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Application.Users;
using StockFlow.Domain.Common;

namespace StockFlow.UnitTests.Application.Messaging;

public class CachingBehaviorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 20, 0, 0, TimeSpan.FromHours(-3));

    private readonly FakeCache _cache = new();
    private readonly CacheOutcome _outcome = new();
    private int _handled;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Cached(string Key) : IQuery<string>, ICachedQuery
    {
        public string CacheGroup => "group";

        public string GetCacheKey(DateOnly today) => $"{Key}:{today:O}";
    }

    private sealed record NotCached : IQuery<string>;

    private sealed record Change : ICommand<string>, IInvalidatesCache
    {
        public IReadOnlyCollection<string> InvalidatedCacheGroups => ["group", "other"];
    }

    /// <summary>One version per group, like the real one.</summary>
    private sealed class FakeCache : IQueryCache
    {
        private readonly Dictionary<string, object?> _answers = [];
        private int _version;

        public bool IsDown { get; set; }

        public List<string> Invalidated { get; } = [];

        public Task<CacheLookup<T>> FindAsync<T>(string group, string key, CancellationToken cancellationToken)
        {
            var slot = $"{group}:{_version}:{key}";
            return Task.FromResult(
                IsDown ? new CacheLookup<T>(false, default, null)
                : _answers.TryGetValue(slot, out var answer) ? new CacheLookup<T>(true, (T?)answer, slot)
                : new CacheLookup<T>(false, default, slot));
        }

        public Task StoreAsync<T>(string slot, T value, CancellationToken cancellationToken)
        {
            _answers[slot] = value;
            return Task.CompletedTask;
        }

        public Task InvalidateAsync(IReadOnlyCollection<string> groups)
        {
            _version++;
            Invalidated.AddRange(groups);
            return Task.CompletedTask;
        }
    }

    private Task<string> SendAsync<TRequest>(TRequest request, Func<Task<string>>? handler = null, DateTimeOffset? now = null)
        where TRequest : IRequest<string> =>
        new CachingBehavior<TRequest, string>(_cache, _outcome, new FixedTimeProvider(now ?? Now))
            .HandleAsync(request, handler ?? (() => Task.FromResult($"answer {++_handled}")), Ct);

    [Fact]
    public async Task CachedQuery_AskedAgain_ShouldNotReachTheHandler()
    {
        (await SendAsync(new Cached("a"))).ShouldBe("answer 1");
        _outcome.IsHit.ShouldBe(false);

        (await SendAsync(new Cached("a"))).ShouldBe("answer 1");
        _outcome.IsHit.ShouldBe(true);
    }

    [Fact]
    public async Task CachedQuery_WithAnotherKey_ShouldReachTheHandler()
    {
        await SendAsync(new Cached("a"));

        (await SendAsync(new Cached("b"))).ShouldBe("answer 2");
    }

    [Fact]
    public async Task CachedQuery_ShouldChangeItsKeyAtMidnightInBrasilia()
    {
        await SendAsync(new Cached("a"));

        (await SendAsync(new Cached("a"), now: Now.AddHours(2))).ShouldBe("answer 1"); // 22:00, already December 3 in UTC
        (await SendAsync(new Cached("a"), now: Now.AddHours(4))).ShouldBe("answer 2"); // 00:00
    }

    [Fact]
    public async Task CachedQuery_WithTheCacheDown_ShouldReachTheHandlerEveryTime()
    {
        _cache.IsDown = true;

        await SendAsync(new Cached("a"));

        (await SendAsync(new Cached("a"))).ShouldBe("answer 2");
        _outcome.IsHit.ShouldBe(false);
    }

    [Fact]
    public async Task CachedQuery_ThatFails_ShouldNotBeStored()
    {
        await Should.ThrowAsync<TimeoutException>(() => SendAsync(new Cached("a"), () => throw new TimeoutException()));

        (await SendAsync(new Cached("a"))).ShouldBe("answer 1");
    }

    [Fact]
    public async Task CachedQuery_InvalidatedWhileItReadTheDatabase_ShouldNotBringTheOldAnswerBack()
    {
        await SendAsync(new Cached("a"), async () =>
        {
            await SendAsync(new Change(), () => Task.FromResult("changed"));
            return "old";
        });

        (await SendAsync(new Cached("a"))).ShouldBe("answer 1");
    }

    [Fact]
    public async Task OtherQuery_ShouldNotUseTheCache()
    {
        await SendAsync(new NotCached());

        (await SendAsync(new NotCached())).ShouldBe("answer 2");
        _outcome.IsHit.ShouldBeNull();
    }

    [Fact]
    public async Task Command_ShouldInvalidateAfterItSucceeds()
    {
        await SendAsync(new Change(), () =>
        {
            _cache.Invalidated.ShouldBeEmpty();
            return Task.FromResult("changed");
        });

        _cache.Invalidated.ShouldBe(["group", "other"]);
    }

    public static TheoryData<Exception> Refusals => [new DomainException("rule", "No."), new NotFoundException("missing", "No.")];

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Command_Refused_ShouldNotInvalidate(Exception refusal)
    {
        (await Should.ThrowAsync<Exception>(() => SendAsync(new Change(), () => throw refusal))).ShouldBeSameAs(refusal);

        _cache.Invalidated.ShouldBeEmpty();
    }

    public static TheoryData<Exception> Doubts =>
        [new OperationCanceledException(), new TimeoutException(), new ConflictException("conflict", "No.")];

    // The database may have saved the change before the failure.
    [Theory]
    [MemberData(nameof(Doubts))]
    public async Task Command_ThatMayHaveBeenSaved_ShouldInvalidate(Exception doubt)
    {
        (await Record.ExceptionAsync(() => SendAsync(new Change(), () => throw doubt))).ShouldBeSameAs(doubt);

        _cache.Invalidated.ShouldBe(["group", "other"]);
    }

    // A new command has to enter one of the two lists, so someone decides.
    [Fact]
    public void EveryCommand_ShouldInvalidateWhatItChanges()
    {
        IInvalidatesCache[] products =
        [
            new CreateProductCommand("P-001", "Parafuso", 1, 1, null, null, null),
            new UpdateProductCommand(Guid.Empty, "Parafuso", 1, 1, null, null, null),
            new DeleteProductCommand(Guid.Empty),
            new LoadDemoDataCommand(),
        ];
        Type[] changeNeitherTheListNorTheCurve =
        [
            typeof(ApprovePurchaseSuggestionCommand), typeof(RejectPurchaseSuggestionCommand), typeof(RecalculateReplenishmentCommand),
            typeof(CreateSalesOrderCommand), typeof(ReserveSalesOrderCommand), typeof(CancelSalesOrderCommand),
            typeof(RegisterStockMovementCommand),
            typeof(CreateFirstManagerCommand), typeof(CreateMissingUsersCommand),
            typeof(LoginCommand), typeof(LogoutCommand), typeof(RefreshSessionCommand),
        ];

        products.ShouldAllBe(c => c.InvalidatedCacheGroups.Order().SequenceEqual(new[] { CacheGroups.AbcReport, CacheGroups.Catalog }));
        ((IInvalidatesCache)new ShipSalesOrderCommand(Guid.Empty)).InvalidatedCacheGroups.ShouldBe([CacheGroups.AbcReport]);

        var commands = typeof(IInvalidatesCache).Assembly.GetTypes()
            .Where(type => type is { IsInterface: false } && type.GetInterfaces().Any(IsCommand))
            .ToLookup(type => type.IsAssignableTo(typeof(IInvalidatesCache)));
        commands[true].ShouldBe([.. products.Select(c => c.GetType()), typeof(ShipSalesOrderCommand)], ignoreOrder: true);
        commands[false].ShouldBe(changeNeitherTheListNorTheCurve, ignoreOrder: true);
    }

    private static bool IsCommand(Type type) =>
        type == typeof(ICommand) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ICommand<>));

    [Fact]
    public void ListProducts_ShouldHaveAKeyPerSearchAndPage()
    {
        var today = new DateOnly(2026, 12, 2);
        ListProductsQuery[] different = [new(null, 1, 20), new(null, 2, 20), new(null, 1, 2), new("a", 1, 20), new("1:20:a", 1, 20)];

        different.Select(query => query.GetCacheKey(today)).Distinct().Count().ShouldBe(different.Length);
        new ListProductsQuery("  ", 1, 20).GetCacheKey(today).ShouldBe(different[0].GetCacheKey(today));
        new ListProductsQuery(" a ", 1, 20).GetCacheKey(today).ShouldBe(different[3].GetCacheKey(today));
    }

    [Fact]
    public void AbcReport_ShouldHaveAKeyPerPageAndDay()
    {
        var today = new DateOnly(2026, 12, 2);

        string[] keys =
        [
            new GetAbcReportQuery(1, 20).GetCacheKey(today),
            new GetAbcReportQuery(2, 20).GetCacheKey(today),
            new GetAbcReportQuery(1, 2).GetCacheKey(today),
            new GetAbcReportQuery(1, 20).GetCacheKey(today.AddDays(1)),
        ];

        keys.Distinct().Count().ShouldBe(keys.Length);
    }
}
