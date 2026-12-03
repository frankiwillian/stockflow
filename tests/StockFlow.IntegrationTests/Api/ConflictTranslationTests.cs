using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Sales;
using StockFlow.IntegrationTests.Persistence;

namespace StockFlow.IntegrationTests.Api;

/// <summary>
/// Races the API cannot reproduce with sequential HTTP calls: two scopes (two requests)
/// work on the same data and the second save must become a ConflictException with the right code.
/// </summary>
public class ConflictTranslationTests(SqlServerFixture database) : ApiTestBase(database)
{
    private const string User = "operador@stockflow";
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task ConcurrentStockChange_ShouldBecomeConcurrencyConflict()
    {
        var product = await CreateProductAsync();
        await using var first = Services.CreateCompanyScope();
        await using var second = Services.CreateCompanyScope();
        var firstStock = first.ServiceProvider.GetRequiredService<IStockRepository>();
        var secondStock = second.ServiceProvider.GetRequiredService<IStockRepository>();
        var firstItem = (await firstStock.GetByProductIdAsync(product.Id, Ct))!;
        var secondItem = (await secondStock.GetByProductIdAsync(product.Id, Ct))!;

        firstStock.AddMovement(firstItem.Receive(5, User, Now));
        await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        secondStock.AddMovement(secondItem.Receive(7, User, Now));
        var exception = await Should.ThrowAsync<ConflictException>(() =>
            second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        exception.Code.ShouldBe("stock.concurrency_conflict");
    }

    [Fact]
    public async Task OrdersRacingForTheLastUnits_ShouldReserveOnlyOnce()
    {
        // Both requests see 5 available, so the domain lets each reserve; only one can win.
        var product = await CreateProductAsync();
        await ReceiveAsync(product.Id, 5);
        await using var first = Services.CreateCompanyScope();
        await using var second = Services.CreateCompanyScope();
        var firstOrder = await NewReservedOrderAsync(first, product.Id, 4);
        var secondOrder = await NewReservedOrderAsync(second, product.Id, 3);
        firstOrder.Status.ShouldBe(SalesOrderStatus.Reserved);
        secondOrder.Status.ShouldBe(SalesOrderStatus.Reserved);

        await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
        var exception = await Should.ThrowAsync<ConflictException>(() =>
            second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        exception.Code.ShouldBe("stock.concurrency_conflict");
        await using var read = Services.CreateCompanyScope();
        var item = (await read.ServiceProvider.GetRequiredService<IStockRepository>().GetByProductIdAsync(product.Id, Ct))!;
        item.Reserved.ShouldBe(4);
        (await read.ServiceProvider.GetRequiredService<ISalesOrderRepository>().GetByIdAsync(secondOrder.Id, Ct)).ShouldBeNull();
    }

    [Fact]
    public async Task ReserveRacingWithCancel_ShouldBecomeSalesOrderConflictAndReserveNothing()
    {
        var product = await CreateProductAsync();
        Guid orderId;
        await using (var setup = Services.CreateCompanyScope())
        {
            var order = await NewReservedOrderAsync(setup, product.Id, 3);
            order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
            await setup.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
            orderId = order.Id;
        }

        await ReceiveAsync(product.Id, 5);
        await using var reserving = Services.CreateCompanyScope();
        await using var cancelling = Services.CreateCompanyScope();
        var reservingOrder = (await reserving.ServiceProvider.GetRequiredService<ISalesOrderRepository>().GetByIdAsync(orderId, Ct))!;
        var reservingStock = (await reserving.ServiceProvider.GetRequiredService<IStockRepository>().GetByProductIdAsync(product.Id, Ct))!;
        var cancellingOrder = (await cancelling.ServiceProvider.GetRequiredService<ISalesOrderRepository>().GetByIdAsync(orderId, Ct))!;

        // The cancel only touches the order, so the stock rowversion cannot catch this race: the order's must.
        cancellingOrder.Cancel([], User, Now);
        await cancelling.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        reservingOrder.Reserve([reservingStock], User, Now);
        var exception = await Should.ThrowAsync<ConflictException>(() =>
            reserving.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        exception.Code.ShouldBe("sales_order.concurrency_conflict");
        await using var read = Services.CreateCompanyScope();
        (await read.ServiceProvider.GetRequiredService<IStockRepository>().GetByProductIdAsync(product.Id, Ct))!.Reserved.ShouldBe(0);
    }

    /// <summary>Creates an order in the scope (not saved) and tries to reserve it, as the create handler does.</summary>
    private static async Task<SalesOrder> NewReservedOrderAsync(AsyncServiceScope scope, Guid productId, int quantity)
    {
        var orders = scope.ServiceProvider.GetRequiredService<ISalesOrderRepository>();
        var stock = scope.ServiceProvider.GetRequiredService<IStockRepository>();
        var item = (await stock.GetByProductIdAsync(productId, Ct))!;
        var order = SalesOrder.Create(await orders.NextNumberAsync(Ct), "Loja Centro", [(productId, quantity)], User, Now);
        order.Reserve([item], User, Now);
        orders.Add(order);
        return order;
    }

    private async Task ReceiveAsync(Guid productId, int quantity)
    {
        await using var scope = Services.CreateCompanyScope();
        var stock = scope.ServiceProvider.GetRequiredService<IStockRepository>();
        var item = (await stock.GetByProductIdAsync(productId, Ct))!;
        stock.AddMovement(item.Receive(quantity, User, Now));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task DuplicateSkuRace_ShouldBecomeDuplicateSkuConflict()
    {
        // Both requests passed the "SKU exists?" check before either saved.
        var sku = Sku.Create(UniqueSku());
        await using var first = Services.CreateCompanyScope();
        await using var second = Services.CreateCompanyScope();

        first.ServiceProvider.GetRequiredService<IProductRepository>().Add(Product.Create(sku, "Primeiro", 1m, 1));
        await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        second.ServiceProvider.GetRequiredService<IProductRepository>().Add(Product.Create(sku, "Segundo", 1m, 1));
        var exception = await Should.ThrowAsync<ConflictException>(() =>
            second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        exception.Code.ShouldBe("product.duplicate_sku");
    }

    [Fact]
    public async Task DeleteRacingWithMovement_ShouldBecomeConflict()
    {
        var product = await CreateProductAsync();
        await using var deleting = Services.CreateCompanyScope();
        await using var moving = Services.CreateCompanyScope();
        var deletingStock = deleting.ServiceProvider.GetRequiredService<IStockRepository>();
        var deletingProducts = deleting.ServiceProvider.GetRequiredService<IProductRepository>();
        var item = (await deletingStock.GetByProductIdAsync(product.Id, Ct))!;
        var entity = (await deletingProducts.GetByIdAsync(product.Id, Ct))!;

        // A movement lands after the delete request loaded the stock item.
        var movingStock = moving.ServiceProvider.GetRequiredService<IStockRepository>();
        var movingItem = (await movingStock.GetByProductIdAsync(product.Id, Ct))!;
        movingStock.AddMovement(movingItem.Receive(1, User, Now));
        await moving.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        deletingStock.Remove(item);
        deletingProducts.Remove(entity);
        await Should.ThrowAsync<ConflictException>(() =>
            deleting.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task ApproveRacingWithReject_ShouldBecomePurchaseSuggestionConflict()
    {
        var product = await CreateProductAsync();
        var suggestion = PurchaseSuggestion.Create(product.Id, 276, 110, 110, Now);
        await AddSuggestionAsync(suggestion);
        await using var approving = Services.CreateCompanyScope();
        await using var rejecting = Services.CreateCompanyScope();
        var approved = (await approving.ServiceProvider.GetRequiredService<IPurchaseSuggestionRepository>().GetByIdAsync(suggestion.Id, Ct))!;
        var rejected = (await rejecting.ServiceProvider.GetRequiredService<IPurchaseSuggestionRepository>().GetByIdAsync(suggestion.Id, Ct))!;

        approved.Approve(User, Now);
        await approving.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        rejected.Reject(User, Now);
        var exception = await Should.ThrowAsync<ConflictException>(() =>
            rejecting.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct));

        exception.Code.ShouldBe("purchase_suggestion.concurrency_conflict");
    }

    [Fact]
    public async Task SecondOpenSuggestionOfAProduct_ShouldBecomeConflict()
    {
        // Two Workers passed the "is there an open one?" check before either saved.
        var product = await CreateProductAsync();
        await AddSuggestionAsync(PurchaseSuggestion.Create(product.Id, 276, 110, 110, Now));

        var exception = await Should.ThrowAsync<ConflictException>(() =>
            AddSuggestionAsync(PurchaseSuggestion.Create(product.Id, 276, 110, 110, Now)));

        exception.Code.ShouldBe("conflict.duplicate_key");
    }

    private async Task AddSuggestionAsync(PurchaseSuggestion suggestion)
    {
        await using var scope = Services.CreateCompanyScope();
        scope.ServiceProvider.GetRequiredService<IPurchaseSuggestionRepository>().Add(suggestion);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
    }
}
