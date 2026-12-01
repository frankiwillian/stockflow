using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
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
        await using var first = Services.CreateAsyncScope();
        await using var second = Services.CreateAsyncScope();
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
    public async Task DuplicateSkuRace_ShouldBecomeDuplicateSkuConflict()
    {
        // Both requests passed the "SKU exists?" check before either saved.
        var sku = Sku.Create(UniqueSku());
        await using var first = Services.CreateAsyncScope();
        await using var second = Services.CreateAsyncScope();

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
        await using var deleting = Services.CreateAsyncScope();
        await using var moving = Services.CreateAsyncScope();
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
}
