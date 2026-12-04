using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Replenishment;
using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Infrastructure;

namespace StockFlow.IntegrationTests.Persistence;

public sealed class ReplenishmentReaderTests : IClassFixture<IsolatedDatabaseFixture>, IAsyncDisposable
{
    private const string User = "operador@stockflow";
    private static readonly DateOnly FirstDay = new(2026, 9, 3);
    private static readonly DateOnly LastDay = new(2026, 12, 1);
    private static readonly DateTimeOffset InWindow = new(2026, 10, 15, 10, 30, 0, TimeSpan.Zero);

    private readonly IsolatedDatabaseFixture _database;
    private readonly ServiceProvider _services;

    public ReplenishmentReaderTests(IsolatedDatabaseFixture database)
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

    private static DateOnly Day(string value) => DateOnly.Parse(value, CultureInfo.InvariantCulture);

    private static StockMovement Ship(StockItem item, int quantity, DateTimeOffset at)
    {
        var order = SalesOrder.Create(1, "Loja Centro", [(item.ProductId, quantity)], User, at);
        order.Reserve([item], User, at);
        return order.Ship([item], User, at).ShouldHaveSingleItem();
    }

    /// <summary>Saves a product, its stock and the movements made by <paramref name="move"/>.</summary>
    private async Task<Product> SaveProductAsync(Func<StockItem, IEnumerable<StockMovement>> move)
    {
        var product = Product.Create(
            Sku.Create($"REP-{Guid.NewGuid():N}"[..16]), "Parafuso sextavado M8", 1.25m, 7, ServiceLevel.FromPercentage(99m), 12, 2.5m);
        var item = StockItem.Create(product.Id);

        await using var context = _database.CreateContext();
        context.Products.Add(product);
        context.StockItems.Add(item);
        context.StockMovements.AddRange(move(item));
        await context.SaveChangesAsync(Ct);
        return product;
    }

    private async Task<T> ReadAsync<T>(Func<IReplenishmentReader, Task<T>> read)
    {
        await using var scope = _services.CreateCompanyScope();
        return await read(scope.ServiceProvider.GetRequiredService<IReplenishmentReader>());
    }

    private async Task<ProductSalesHistory?> ReadSalesAsync(Product product)
    {
        var sales = await ReadAsync(reader => reader.ListSalesAsync(FirstDay, LastDay, productIds: null, Ct));
        return sales.SingleOrDefault(history => history.ProductId == product.Id);
    }

    [Fact]
    public async Task ListSales_ShouldCountOnlySales()
    {
        var product = await SaveProductAsync(item =>
        [
            item.Receive(1000, User, InWindow.AddDays(-5)),
            item.Issue(200, User, InWindow.AddDays(-4), "Perda"),
            item.Adjust(-100, User, InWindow.AddDays(-3), "Inventário"),
            Ship(item, 30, InWindow),
            Ship(item, 12, InWindow.AddHours(2)),
            Ship(item, 7, InWindow.AddDays(1)),
        ]);

        var history = (await ReadSalesAsync(product)).ShouldNotBeNull();

        history.FirstSaleOn.ShouldBe(Day("2026-10-15"));
        history.Sales.ShouldBe([new DailySales(Day("2026-10-15"), 42), new DailySales(Day("2026-10-16"), 7)], ignoreOrder: true);
    }

    [Fact]
    public async Task ListSales_ShouldGroupByUtcDay()
    {
        // 22:00 in São Paulo is already the next day in UTC.
        var product = await SaveProductAsync(item =>
        [
            item.Receive(10, User, InWindow),
            Ship(item, 3, At("2026-10-20T22:00:00-03:00")),
            Ship(item, 4, At("2026-10-21T10:00:00Z")),
        ]);

        var history = (await ReadSalesAsync(product)).ShouldNotBeNull();

        history.FirstSaleOn.ShouldBe(Day("2026-10-21"));
        history.Sales.ShouldHaveSingleItem().ShouldBe(new DailySales(Day("2026-10-21"), 7));
    }

    [Theory]
    [InlineData("2026-09-02T23:59:59.9999999Z", false)]
    [InlineData("2026-09-03T00:00:00Z", true)]
    [InlineData("2026-12-01T23:59:59.9999999Z", true)]
    [InlineData("2026-12-02T00:00:00Z", false)]
    public async Task ListSales_ShouldRespectTheWindowLimits(string soldAt, bool expected)
    {
        var product = await SaveProductAsync(item => [item.Receive(5, User, At(soldAt)), Ship(item, 5, At(soldAt))]);

        var history = (await ReadSalesAsync(product)).ShouldNotBeNull();

        history.Sales.Any().ShouldBe(expected);
    }

    [Fact]
    public async Task ListSales_ShouldReturnAFirstSaleOlderThanTheWindow()
    {
        var product = await SaveProductAsync(item =>
        [
            item.Receive(10, User, At("2025-01-10T08:00:00Z")),
            Ship(item, 2, At("2025-01-10T09:00:00Z")),
            Ship(item, 3, InWindow),
        ]);

        var history = (await ReadSalesAsync(product)).ShouldNotBeNull();

        history.FirstSaleOn.ShouldBe(Day("2025-01-10"));
        history.Sales.ShouldHaveSingleItem().Quantity.ShouldBe(3);
    }

    [Fact]
    public async Task ListSales_ProductThatNeverSold_ShouldBeLeftOut()
    {
        var product = await SaveProductAsync(item => [item.Receive(10, User, InWindow)]);

        (await ReadSalesAsync(product)).ShouldBeNull();
    }

    [Fact]
    public async Task ListSales_AboveTheIntRangeInOneDay_ShouldNotOverflow()
    {
        var product = await SaveProductAsync(item =>
        [
            item.Receive(int.MaxValue, User, InWindow),
            Ship(item, int.MaxValue, InWindow),
            item.Receive(int.MaxValue, User, InWindow),
            Ship(item, int.MaxValue, InWindow),
        ]);

        var history = (await ReadSalesAsync(product)).ShouldNotBeNull();

        history.Sales.ShouldHaveSingleItem().Quantity.ShouldBe(2L * int.MaxValue);
    }

    [Fact]
    public async Task ListProducts_ShouldReturnAvailableWithoutReservations()
    {
        var product = await SaveProductAsync(item =>
        {
            var received = item.Receive(100, User, InWindow);
            SalesOrder.Create(1, "Loja Centro", [(item.ProductId, 30)], User, InWindow).Reserve([item], User, InWindow);
            return [received];
        });

        var products = await ReadAsync(reader => reader.ListProductsAsync(productIds: null, Ct));

        var stock = products.Where(row => row.Product.Id == product.Id).ShouldHaveSingleItem();
        (stock.OnHand, stock.Reserved, stock.Available).ShouldBe((100, 30, 70));
        stock.Product.Sku.ShouldBe(product.Sku);
        stock.Product.ServiceLevel.ShouldBe(product.ServiceLevel);
        stock.Product.PackMultiple.ShouldBe(12);
        stock.Product.ManualDailyDemand.ShouldBe(2.5m);
    }

    [Fact]
    public async Task WithProductIds_ShouldReadOnlyThose()
    {
        async Task<Product> SaveSoldAsync(int quantity) => await SaveProductAsync(item =>
            [item.Receive(100, User, InWindow), Ship(item, quantity, InWindow)]);
        var first = await SaveSoldAsync(1);
        var second = await SaveSoldAsync(2);
        await SaveSoldAsync(3);
        Guid[] ids = [first.Id, second.Id, Guid.NewGuid()];

        var products = await ReadAsync(reader => reader.ListProductsAsync(ids, Ct));
        var sales = await ReadAsync(reader => reader.ListSalesAsync(FirstDay, LastDay, ids, Ct));

        products.Select(p => (p.Product.Id, p.Available)).ShouldBe([(first.Id, 99), (second.Id, 98)], ignoreOrder: true);
        sales.Select(s => (s.ProductId, s.Sales.Single().Quantity)).ShouldBe([(first.Id, 1L), (second.Id, 2L)], ignoreOrder: true);
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
