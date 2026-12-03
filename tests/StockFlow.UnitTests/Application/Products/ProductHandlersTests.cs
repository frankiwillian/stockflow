using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application.Products;

public class ProductHandlersTests
{
    private readonly Mock<IProductRepository> products = new();
    private readonly Mock<IStockRepository> stock = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly Mock<IPurchaseSuggestionRepository> suggestions = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CreateProductCommand NewCommand() => new(
        Sku: "par-m8",
        Name: "Parafuso sextavado M8",
        UnitCost: 1.25m,
        LeadTimeDays: 7,
        ServiceLevel: null,
        PackMultiple: null,
        ManualDailyDemand: null);

    private static Product ExistingProduct() =>
        Product.Create(Sku.Create("PAR-M8"), "Parafuso sextavado M8", 1.25m, 7, ServiceLevel.Default, 1, null);

    [Fact]
    public async Task CreateProduct_ShouldAddProductAndStockItemAndSaveOnce()
    {
        var handler = new CreateProductHandler(products.Object, stock.Object, unitOfWork.Object);

        var response = await handler.HandleAsync(NewCommand(), Ct);

        response.Sku.ShouldBe("PAR-M8");
        response.ServiceLevel.ShouldBe(95m);
        response.PackMultiple.ShouldBe(1);
        products.Verify(p => p.Add(It.Is<Product>(product => product.Id == response.Id)), Times.Once);
        stock.Verify(s => s.Add(It.Is<StockItem>(item => item.ProductId == response.Id && item.OnHand == 0)), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateProduct_WithDuplicateSku_ShouldThrowConflictWithoutSaving()
    {
        products.Setup(p => p.SkuExistsAsync(It.IsAny<Sku>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new CreateProductHandler(products.Object, stock.Object, unitOfWork.Object);

        var exception = await Should.ThrowAsync<ConflictException>(() => handler.HandleAsync(NewCommand(), Ct));

        exception.Code.ShouldBe("product.duplicate_sku");
        products.Verify(p => p.Add(It.IsAny<Product>()), Times.Never);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetProduct_WithUnknownId_ShouldThrowNotFound()
    {
        var handler = new GetProductHandler(products.Object);

        var exception = await Should.ThrowAsync<NotFoundException>(() => handler.HandleAsync(new GetProductQuery(Guid.NewGuid()), Ct));

        exception.Code.ShouldBe("product.not_found");
    }

    [Fact]
    public async Task UpdateProduct_WithOmittedOptionalFields_ShouldRestoreDefaults()
    {
        var product = Product.Create(Sku.Create("PAR-M8"), "Parafuso", 1.25m, 7, ServiceLevel.FromPercentage(99m), 50, 12m);
        products.Setup(p => p.GetByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        var handler = new UpdateProductHandler(products.Object, unitOfWork.Object);

        var response = await handler.HandleAsync(
            new UpdateProductCommand(product.Id, "Parafuso zincado", 1.32m, 10, ServiceLevel: null, PackMultiple: null, ManualDailyDemand: null),
            Ct);

        response.Name.ShouldBe("Parafuso zincado");
        response.ServiceLevel.ShouldBe(95m);
        response.PackMultiple.ShouldBe(1);
        response.ManualDailyDemand.ShouldBeNull();
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteProduct_WithMovements_ShouldThrowConflict()
    {
        var product = ExistingProduct();
        products.Setup(p => p.GetByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        stock.Setup(s => s.HasMovementsAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new DeleteProductHandler(products.Object, stock.Object, suggestions.Object, unitOfWork.Object);

        var exception = await Should.ThrowAsync<ConflictException>(() => handler.HandleAsync(new DeleteProductCommand(product.Id), Ct));

        exception.Code.ShouldBe("product.has_movements");
        products.Verify(p => p.Remove(It.IsAny<Product>()), Times.Never);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteProduct_WithoutMovements_ShouldRemoveProductAndStockItem()
    {
        var product = ExistingProduct();
        var item = StockItem.Create(product.Id);
        products.Setup(p => p.GetByIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        stock.Setup(s => s.GetByProductIdAsync(product.Id, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        var handler = new DeleteProductHandler(products.Object, stock.Object, suggestions.Object, unitOfWork.Object);

        await handler.HandleAsync(new DeleteProductCommand(product.Id), Ct);

        stock.Verify(s => s.Remove(item), Times.Once);
        products.Verify(p => p.Remove(product), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
