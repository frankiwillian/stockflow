using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Persistence.Repositories;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Jobs;

/// <summary>The recalculation of one company on a real database, without Hangfire in the way.</summary>
public sealed class RecalculationTests : IClassFixture<IsolatedDatabaseFixture>, IAsyncDisposable
{
    private const string User = "operador";
    private static readonly DateTimeOffset Today = new(DateTime.UtcNow.Date, TimeSpan.Zero);

    private readonly IsolatedDatabaseFixture _database;
    private readonly ServiceProvider _services;

    public RecalculationTests(IsolatedDatabaseFixture database)
    {
        _database = database;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:SqlServer", database.ConnectionString)])
            .Build();
        _services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddLogging()
            .AddSingleton<ICurrentUser, SystemUser>()
            .AddApplication()
            .AddInfrastructure()
            .BuildServiceProvider();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class SystemUser : ICurrentUser
    {
        public string Name => "system";
    }

    /// <summary>Manual demand of 10 a day and lead time of 9 days: the reorder point is 90 and the EOQ is 276.</summary>
    private async Task<Product> SaveProductAsync(
        Func<StockItem, IEnumerable<StockMovement>>? move = null,
        Func<Product, IEnumerable<PurchaseSuggestion>>? suggest = null,
        Guid? companyId = null)
    {
        var product = Product.Create(
            Sku.Create($"JOB-{Guid.NewGuid():N}"[..16]), "Parafuso", 20m, 9, packMultiple: 12, manualDailyDemand: 10m);
        var item = StockItem.Create(product.Id);
        await using var context = _database.CreateContext(companyId);
        context.AddRange(product, item);
        context.AddRange(move?.Invoke(item) ?? []);
        context.AddRange(suggest?.Invoke(product) ?? []);
        await context.SaveChangesAsync(Ct);
        return product;
    }

    private static PurchaseSuggestion Decided(Product product, DateTimeOffset at, bool approve)
    {
        var suggestion = PurchaseSuggestion.Create(product.Id, 276, 10, 90, at.AddHours(-1));
        if (approve)
        {
            suggestion.Approve("comprador", at);
        }
        else
        {
            suggestion.Reject("comprador", at);
        }

        return suggestion;
    }

    private async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, Guid? companyId = null)
    {
        await using var scope = _services.CreateCompanyScope(companyId);
        return await scope.ServiceProvider.GetRequiredService<ISender>().SendAsync(request, Ct);
    }

    private Task<RecalculationResult> RecalculateAsync(Guid? companyId = null) =>
        SendAsync(new RecalculateReplenishmentCommand(), companyId);

    private async Task<List<PurchaseSuggestion>> SuggestionsOfAsync(Product product, Guid? companyId = null)
    {
        await using var context = _database.CreateContext(companyId);
        return await context.PurchaseSuggestions.Where(s => s.ProductId == product.Id).OrderBy(s => s.CreatedAt).ToListAsync(Ct);
    }

    private async Task<ProductIndicators?> IndicatorsOfAsync(Product product, Guid? companyId = null)
    {
        await using var context = _database.CreateContext(companyId);
        return await context.ProductIndicators.SingleOrDefaultAsync(i => i.ProductId == product.Id, Ct);
    }

    [Fact]
    public async Task Recalculate_ShouldStoreTheIndicatorsFromTheSales()
    {
        var product = await SaveProductAsync(item =>
        {
            var movements = new List<StockMovement> { item.Receive(441, User, Today.AddDays(-34)) };
            for (var day = 33; day >= 1; day--)
            {
                var order = SalesOrder.Create(1, "Loja", [(item.ProductId, day <= 4 ? 18 : day <= 8 ? 2 : 10)], User, Today.AddDays(-day));
                order.Reserve([item], User, Today.AddDays(-day));
                movements.AddRange(order.Ship([item], User, Today.AddDays(-day)));
            }

            return movements;
        });

        await RecalculateAsync();

        var stored = (await IndicatorsOfAsync(product)).ShouldNotBeNull();
        (stored.AverageDailyDemand, stored.DemandStandardDeviation, stored.DemandSource).ShouldBe((10m, 4m, DemandSource.SalesHistory));
        (stored.SafetyStock, stored.ReorderPoint, stored.EconomicOrderQuantity).ShouldBe((20, 110, 276));
        stored.AbcClass.ShouldBe(AbcClass.A);
        stored.CalculatedAt.ShouldBeGreaterThan(Today);
        (await SuggestionsOfAsync(product)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Recalculate_Twice_ShouldUpdateTheRowAndNotRepeatTheSuggestion()
    {
        var product = await SaveProductAsync();

        await RecalculateAsync();
        var first = (await IndicatorsOfAsync(product)).ShouldNotBeNull();
        var second = await RecalculateAsync();

        second.SuggestionsCreated.ShouldBe(0);
        second.ProductsCalculated.ShouldBeGreaterThan(0);
        (await IndicatorsOfAsync(product)).ShouldNotBeNull().CalculatedAt.ShouldBeGreaterThan(first.CalculatedAt);
        var suggestion = (await SuggestionsOfAsync(product)).ShouldHaveSingleItem();
        (suggestion.Available, suggestion.ReorderPoint, suggestion.Quantity, suggestion.Status)
            .ShouldBe((0, 90, 276, PurchaseSuggestionStatus.Open));
    }

    [Fact]
    public async Task Recalculate_AfterTheReorderPointRisesPastTheBalance_ShouldSuggestThePurchase()
    {
        var product = await SaveProductAsync(item => [item.Receive(100, User, Today.AddDays(-5))]);
        await RecalculateAsync();
        (await SuggestionsOfAsync(product)).ShouldBeEmpty();

        // The supplier got slower: no stock moved, so no event would ever say it.
        await using (var context = _database.CreateContext())
        {
            (await context.Products.SingleAsync(p => p.Id == product.Id, Ct)).Update("Parafuso", 20m, 12, product.ServiceLevel, 12, 10m);
            await context.SaveChangesAsync(Ct);
        }

        await RecalculateAsync();

        var suggestion = (await SuggestionsOfAsync(product)).ShouldHaveSingleItem();
        (suggestion.Available, suggestion.ReorderPoint).ShouldBe((100, 120));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Recalculate_AfterADecision_ShouldWaitForGoodsToArrive(bool approve)
    {
        var decidedAt = Today.AddDays(-2);
        IEnumerable<PurchaseSuggestion> Decide(Product product) => [Decided(product, decidedAt, approve)];

        var waiting = await SaveProductAsync(item => [item.Receive(10, User, decidedAt.AddDays(-1))], Decide);
        // What leaves or is written off is not an arrival.
        var stillFalling = await SaveProductAsync(
            item =>
            [
                item.Receive(50, User, decidedAt.AddDays(-1)),
                item.Issue(5, User, decidedAt.AddHours(1), "Perda"),
                item.Adjust(-5, User, decidedAt.AddHours(2), "Inventário"),
            ],
            Decide);
        var arrived = await SaveProductAsync(item => [item.Receive(10, User, decidedAt.AddHours(1))], Decide);
        var found = await SaveProductAsync(item => [item.Adjust(10, User, decidedAt.AddHours(1), "Inventário")], Decide);

        await RecalculateAsync();

        (await SuggestionsOfAsync(waiting)).ShouldHaveSingleItem();
        (await SuggestionsOfAsync(stillFalling)).ShouldHaveSingleItem();
        (await SuggestionsOfAsync(arrived)).Select(s => s.Status).Last().ShouldBe(PurchaseSuggestionStatus.Open);
        (await SuggestionsOfAsync(found)).Select(s => s.Status).Last().ShouldBe(PurchaseSuggestionStatus.Open);
    }

    [Fact]
    public async Task Recalculate_WithAnOpenSuggestionAfterADecision_ShouldNotRepeatIt()
    {
        var product = await SaveProductAsync(
            item => [item.Receive(10, User, Today.AddDays(-1))],
            product =>
            [
                Decided(product, Today.AddDays(-2), approve: true),
                PurchaseSuggestion.Create(product.Id, 276, 10, 90, Today.AddDays(-1)),
            ]);

        await RecalculateAsync();

        (await SuggestionsOfAsync(product)).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Recalculate_ShouldNotTouchAnotherCompany()
    {
        var ofFirst = await SaveProductAsync();
        var ofSecond = await SaveProductAsync(companyId: TestCompanies.Second);

        await RecalculateAsync(TestCompanies.Second);

        (await IndicatorsOfAsync(ofSecond, TestCompanies.Second)).ShouldNotBeNull();
        (await SuggestionsOfAsync(ofSecond, TestCompanies.Second)).ShouldHaveSingleItem();
        (await IndicatorsOfAsync(ofFirst)).ShouldBeNull();
        (await SuggestionsOfAsync(ofFirst)).ShouldBeEmpty();
    }

    // Registered by mistake, and the job suggested buying it before anyone noticed.
    [Fact]
    public async Task DeleteProduct_ThatNeverMovedButWasSuggested_ShouldTakeTheSuggestionAlong()
    {
        var product = await SaveProductAsync();
        await RecalculateAsync();
        (await SuggestionsOfAsync(product)).ShouldHaveSingleItem();

        await SendAsync(new DeleteProductCommand(product.Id));

        (await SuggestionsOfAsync(product)).ShouldBeEmpty();
        (await IndicatorsOfAsync(product)).ShouldBeNull();
    }

    [Fact]
    public async Task DeleteProduct_WithAnApprovedPurchase_ShouldBeRefused()
    {
        var product = await SaveProductAsync(suggest: product => [Decided(product, Today, approve: true)]);

        var conflict = await Should.ThrowAsync<ConflictException>(() => SendAsync(new DeleteProductCommand(product.Id)));

        conflict.Code.ShouldBe("product.has_approved_purchase");
        (await SuggestionsOfAsync(product)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ListSuggestedAfter_ShouldFindOnlyWhatWasMadeLater()
    {
        var product = await SaveProductAsync(suggest: product => [Decided(product, Today.AddHours(1), approve: false)]); // made at Today
        await using var context = _database.CreateContext();
        var repository = new PurchaseSuggestionRepository(context);

        (await repository.ListSuggestedAfterAsync([product.Id], Today.AddSeconds(-1), Ct)).ShouldBe([product.Id]);
        (await repository.ListSuggestedAfterAsync([product.Id], Today, Ct)).ShouldBeEmpty();
        (await repository.ListSuggestedAfterAsync([Guid.NewGuid()], Today.AddSeconds(-1), Ct)).ShouldBeEmpty();
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
