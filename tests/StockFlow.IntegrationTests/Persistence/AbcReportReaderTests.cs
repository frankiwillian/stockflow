using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Reports;
using StockFlow.Domain.Products;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Infrastructure;

namespace StockFlow.IntegrationTests.Persistence;

public sealed class AbcReportReaderTests : IClassFixture<IsolatedDatabaseFixture>, IAsyncDisposable
{
    private const string User = "operador@stockflow";
    private static readonly DateOnly FirstDay = new(2025, 12, 3);
    private static readonly DateOnly LastDay = new(2026, 12, 2);
    private static readonly DateTimeOffset InPeriod = new(2026, 6, 15, 10, 30, 0, TimeSpan.Zero);

    private readonly IsolatedDatabaseFixture _database;
    private readonly ServiceProvider _services;

    public AbcReportReaderTests(IsolatedDatabaseFixture database)
    {
        _database = database;

        // The same registration the Api uses, so the connection and the retry policy are the real ones.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:SqlServer"] = database.ConnectionString })
            .Build();
        _services = new ServiceCollection().AddSingleton<IConfiguration>(configuration).AddInfrastructure().BuildServiceProvider();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset At(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);

    private static StockMovement Ship(StockItem item, int quantity, DateTimeOffset at)
    {
        var order = SalesOrder.Create(1, "Loja Centro", [(item.ProductId, quantity)], User, at);
        order.Reserve([item], User, at);
        return order.Ship([item], User, at).ShouldHaveSingleItem();
    }

    /// <summary>Saves a product, its stock and the movements made by <paramref name="move"/>.</summary>
    private async Task<Product> SaveProductAsync(decimal unitCost, Func<StockItem, IEnumerable<StockMovement>> move)
    {
        var product = Product.Create(Sku.Create($"ABC-{Guid.NewGuid():N}"[..16]), "Parafuso sextavado M8", unitCost, 7);
        var item = StockItem.Create(product.Id);

        await using var context = _database.CreateContext();
        context.Products.Add(product);
        context.StockItems.Add(item);
        context.StockMovements.AddRange(move(item));
        await context.SaveChangesAsync(Ct);
        return product;
    }

    private async Task<ProductSales> ReadAsync(Product product)
    {
        await using var scope = _services.CreateCompanyScope();
        var sales = await scope.ServiceProvider.GetRequiredService<IAbcReportReader>().ListSalesAsync(FirstDay, LastDay, Ct);
        return sales.Where(row => row.ProductId == product.Id).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ListSales_ShouldSumOnlyTheSales()
    {
        var product = await SaveProductAsync(1.2345m, item =>
        [
            item.Receive(1000, User, InPeriod),
            item.Issue(200, User, InPeriod, "Perda"),
            item.Adjust(-100, User, InPeriod, "Inventário"),
            Ship(item, 30, InPeriod),
            Ship(item, 12, InPeriod.AddMonths(1)),
        ]);

        var sales = await ReadAsync(product);

        // 42 × 1.2345 = 51.8490
        sales.ShouldBe(new ProductSales(product.Id, product.Sku.Value, product.Name, 1.2345m, 42, 51.849m));
    }

    [Theory]
    [InlineData("2025-12-02T23:59:59.9999999-03:00", 0)]
    [InlineData("2025-12-03T00:00:00-03:00", 5)]
    [InlineData("2025-12-03T03:00:00Z", 5)] // the same instant, in UTC, which is how the system stores it
    [InlineData("2026-12-02T23:00:00-03:00", 5)] // already December 3 in UTC
    [InlineData("2026-12-03T02:59:59.9999999Z", 5)]
    [InlineData("2026-12-03T00:00:00-03:00", 0)]
    public async Task ListSales_ShouldCountFromTheStartOfTheFirstDayToTheEndOfTheLast(string soldAt, long expectedQuantity)
    {
        var product = await SaveProductAsync(2m, item => [item.Receive(5, User, At(soldAt)), Ship(item, 5, At(soldAt))]);

        (await ReadAsync(product)).QuantitySold.ShouldBe(expectedQuantity);
    }

    [Fact]
    public async Task ListSales_ProductWithoutSales_ShouldComeWithZero()
    {
        var product = await SaveProductAsync(2m, _ => []);

        var sales = await ReadAsync(product);

        sales.QuantitySold.ShouldBe(0);
        sales.ConsumptionValue.ShouldBe(0m);
    }

    [Fact]
    public async Task ListSales_AfterACostChange_ShouldUseTheCurrentCost()
    {
        var product = await SaveProductAsync(2m, item => [item.Receive(10, User, InPeriod), Ship(item, 10, InPeriod)]);
        await using (var context = _database.CreateContext())
        {
            await context.Products
                .Where(p => p.Id == product.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(p => p.UnitCost, 3m), Ct);
        }

        var sales = await ReadAsync(product);

        sales.UnitCost.ShouldBe(3m);
        sales.ConsumptionValue.ShouldBe(30m);
    }

    [Fact]
    public async Task ListSales_AboveTheIntRange_ShouldNotOverflow()
    {
        var product = await SaveProductAsync(Product.MaxDecimalValue, item =>
        [
            item.Receive(int.MaxValue, User, InPeriod),
            Ship(item, int.MaxValue, InPeriod),
            item.Receive(int.MaxValue, User, InPeriod),
            Ship(item, int.MaxValue, InPeriod),
        ]);

        var sales = await ReadAsync(product);

        sales.QuantitySold.ShouldBe(2L * int.MaxValue);
        sales.ConsumptionValue.ShouldBe(2L * int.MaxValue * Product.MaxDecimalValue);
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
