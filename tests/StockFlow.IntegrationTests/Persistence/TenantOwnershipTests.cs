using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using StockFlow.Application.Common;
using StockFlow.Domain.Abc;
using StockFlow.Domain.Companies;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Messaging;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Reports;
using StockFlow.Infrastructure.Persistence.Repositories;

namespace StockFlow.IntegrationTests.Persistence;

/// <summary>What one company reads and saves, without the Api in the way.</summary>
public class TenantOwnershipTests(IsolatedDatabaseFixture database) : IClassFixture<IsolatedDatabaseFixture>
{
    private const string UserName = "gestor";
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private static readonly Type[] WithoutOwnerOnPurpose =
    [
        // The login finds the user, and through them the company, before there is one in the scope.
        typeof(Company), typeof(User), typeof(UserSession),
        // The Worker publishes and cleans up the events of every company.
        typeof(OutboxMessage), typeof(ProcessedMessage),
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private StockFlowDbContext WithoutCompany() =>
        new(new DbContextOptionsBuilder<StockFlowDbContext>().UseSqlServer(database.ConnectionString).Options, new TenantContext());

    private static Product NewProduct(string? sku = null) =>
        Product.Create(Sku.Create(sku ?? $"OWN-{Guid.NewGuid():N}"[..16]), "Parafuso", 2m, 7);

    /// <summary>One record of each kind, with a sale in the history.</summary>
    private async Task<Product> SaveEverythingAsync(Guid companyId)
    {
        var product = NewProduct();
        var item = StockItem.Create(product.Id);
        await using var context = database.CreateContext(companyId);
        var order = SalesOrder.Create(await new SalesOrderRepository(context).NextNumberAsync(Ct), "Loja", [(product.Id, 3)], UserName, Now);
        context.AddRange(product, item, order, item.Receive(10, UserName, Now), PurchaseSuggestion.Create(product.Id, 5, 1, 4, Now));
        context.Add(ProductIndicators.Create(
            product.Id, DailyDemand.Estimate([], null, DateOnly.FromDateTime(Now.UtcDateTime), 1m), new ReplenishmentLevels(0, 7, 5), AbcClass.A, Now));
        order.Reserve([item], UserName, Now);
        context.AddRange(order.Ship([item], UserName, Now));
        await context.SaveChangesAsync(Ct);
        return product;
    }

    // A new entity has to choose: it belongs to a company, or it enters the list with a reason.
    [Fact]
    public void EveryEntity_ShouldHaveAnOwnerAndTheFilterOrBeAnExceptionOnPurpose()
    {
        using var context = database.CreateContext();
        var roots = context.Model.GetEntityTypes().Where(type => !type.IsOwned()).ToList();

        roots.Where(type => !type.IsOwnedByTenant()).Select(type => type.ClrType).ShouldBe(WithoutOwnerOnPurpose, ignoreOrder: true);
        roots.Where(type => type.IsOwnedByTenant() && type.GetDeclaredQueryFilters().Count == 0).ShouldBeEmpty();
        roots.Count.ShouldBeGreaterThan(WithoutOwnerOnPurpose.Length);
    }

    [Fact]
    public async Task Queries_ShouldOnlySeeTheRecordsOfTheCompany()
    {
        var product = await SaveEverythingAsync(TestCompanies.First);

        (await CountAsync(TestCompanies.First)).ShouldBe([1, 1, 2, 1, 1, 1]);
        (await CountAsync(TestCompanies.Second)).ShouldBe([0, 0, 0, 0, 0, 0]);

        async Task<int[]> CountAsync(Guid companyId)
        {
            await using var context = database.CreateContext(companyId);
            return
            [
                await context.Products.CountAsync(p => p.Id == product.Id, Ct),
                await context.StockItems.CountAsync(i => i.ProductId == product.Id, Ct),
                await context.StockMovements.CountAsync(m => m.ProductId == product.Id, Ct),
                await context.SalesOrders.CountAsync(o => o.Items.Any(i => i.ProductId == product.Id), Ct),
                await context.PurchaseSuggestions.CountAsync(s => s.ProductId == product.Id, Ct),
                await context.ProductIndicators.CountAsync(i => i.ProductId == product.Id, Ct),
            ];
        }
    }

    [Fact]
    public async Task DapperReaders_ShouldOnlySeeTheRecordsOfTheCompany()
    {
        var ofFirst = await SaveEverythingAsync(TestCompanies.First);
        var ofSecond = await SaveEverythingAsync(TestCompanies.Second);
        var day = DateOnly.FromDateTime(Now.UtcDateTime);

        await using var context = database.CreateContext(TestCompanies.Second);
        var abc = (await new AbcReportReader(context).ListSalesAsync(day, day, Ct)).Select(row => row.ProductId).ToList();
        var replenishment = new ReplenishmentReader(context);
        var sales = (await replenishment.ListSalesAsync(day, day, productIds: null, Ct)).Select(row => row.ProductId).ToList();
        var asked = await replenishment.ListSalesAsync(day, day, [ofFirst.Id, ofSecond.Id], Ct);
        var products = (await replenishment.ListProductsAsync(productIds: null, Ct)).Select(row => row.Product.Id).ToList();
        var history = (await new PurchaseSuggestionRepository(context).ListHistoryAsync(Ct)).Keys.ToList();

        foreach (var seen in new[] { abc, sales, products, history })
        {
            seen.ShouldContain(ofSecond.Id);
            seen.ShouldNotContain(ofFirst.Id);
        }

        asked.ShouldHaveSingleItem().ProductId.ShouldBe(ofSecond.Id);
    }

    [Fact]
    public async Task WithoutCompany_ShouldFailInsteadOfReadingOrSavingEverything()
    {
        await SaveEverythingAsync(TestCompanies.First);
        await using var context = WithoutCompany();

        await Should.ThrowAsync<InvalidOperationException>(() => context.Products.ToListAsync(Ct));
        await Should.ThrowAsync<InvalidOperationException>(() => context.StockMovements.CountAsync(Ct));

        context.Products.Add(NewProduct());
        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Ct));
        Should.Throw<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public async Task SameSku_InTwoCompanies_ShouldBeTwoProducts()
    {
        var sku = $"OWN-{Guid.NewGuid():N}"[..16];
        await AddAsync(TestCompanies.First);
        await AddAsync(TestCompanies.Second);

        await Should.ThrowAsync<DbUpdateException>(() => AddAsync(TestCompanies.Second));

        async Task AddAsync(Guid companyId)
        {
            await using var context = database.CreateContext(companyId);
            context.Products.Add(NewProduct(sku));
            await context.SaveChangesAsync(Ct);
        }
    }

    // No repository gives a record of another company. This is for the code that finds a way around the filter.
    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task RecordOfAnotherCompany_ShouldNotBeSaved(EntityState state)
    {
        var product = await SaveEverythingAsync(TestCompanies.First);
        await using var context = database.CreateContext(TestCompanies.Second);
        var stolen = await context.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == product.Id, Ct);

        context.Entry(stolen).State = state;
        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Ct));

        // Nor by taking it first.
        context.Entry(stolen).Property(TenantOwnership.TenantId).CurrentValue = TestCompanies.Second;
        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task NewRecord_WithAnotherOwner_ShouldNotBeSaved()
    {
        await using var context = database.CreateContext(TestCompanies.First);
        context.Entry(context.Products.Add(NewProduct()).Entity).Property(TenantOwnership.TenantId).CurrentValue = TestCompanies.Second;

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task OrderNumbers_ShouldStartAtOneInEachCompany()
    {
        var companies = new[] { Company.Create($"Empresa {Guid.NewGuid()}", Now), Company.Create($"Empresa {Guid.NewGuid()}", Now) };
        await using (var context = WithoutCompany())
        {
            context.Companies.AddRange(companies);
            await context.SaveChangesAsync(Ct);
        }

        (await NextAsync(companies[0].Id)).ShouldBe(1);
        (await NextAsync(companies[0].Id)).ShouldBe(2);
        (await NextAsync(companies[1].Id)).ShouldBe(1);

        // At once, nobody gets the number of another.
        var atOnce = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => NextAsync(companies[0].Id)));
        atOnce.Order().ShouldBe(Enumerable.Range(3, 20));
    }

    private async Task<int> NextAsync(Guid companyId)
    {
        await using var context = database.CreateContext(companyId);
        return await new SalesOrderRepository(context).NextNumberAsync(Ct);
    }
}
