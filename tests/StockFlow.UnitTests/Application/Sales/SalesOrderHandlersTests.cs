using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application.Sales;

public class SalesOrderHandlersTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = Created.AddHours(3);

    private readonly Mock<ISalesOrderRepository> orders = new();
    private readonly Mock<IStockRepository> stock = new();
    private readonly Mock<IProductRepository> products = new();
    private readonly List<Product> catalog = [];
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly Mock<ICurrentUser> currentUser = new();
    private readonly FixedTimeProvider clock = new(Now);
    private readonly RecordingOutbox outbox = new();

    public SalesOrderHandlersTests()
    {
        currentUser.Setup(u => u.Name).Returns("maria");
        products.Setup(p => p.ListByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) => [.. catalog.Where(p => ids.Contains(p.Id))]);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private StockItem StockWith(int onHand, string sku = "PAR-M8", string name = "Parafuso")
    {
        var product = Product.Create(Sku.Create(sku), name, 1.25m, 7);
        catalog.Add(product);
        var item = StockItem.Create(product.Id);
        if (onHand > 0)
        {
            item.Receive(onHand, "estoquista", Created);
        }

        return item;
    }

    private void GivenStock(params StockItem[] items) =>
        stock.Setup(s => s.ListByProductIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) => [.. items.Where(i => ids.Contains(i.ProductId))]);

    /// <summary>A saved order of 3 units of the product, taken to Reserved (or AwaitingStock without stock).</summary>
    private SalesOrder GivenOrder(StockItem item, bool reserve = true)
    {
        var order = SalesOrder.Create(7, "Loja Centro", [(item.ProductId, 3)], "vendedor", Created);
        if (reserve)
        {
            order.Reserve([item], "vendedor", Created);
        }

        orders.Setup(o => o.GetByIdAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        GivenStock(item);
        return order;
    }

    private CreateSalesOrderHandler NewCreateHandler() =>
        new(orders.Object, stock.Object, products.Object, unitOfWork.Object, outbox, currentUser.Object, clock);

    private ShipSalesOrderHandler NewShipHandler() =>
        new(orders.Object, stock.Object, products.Object, unitOfWork.Object, currentUser.Object, clock);

    private CancelSalesOrderHandler NewCancelHandler() =>
        new(orders.Object, stock.Object, products.Object, unitOfWork.Object, outbox, currentUser.Object, clock);

    private ReserveSalesOrderHandler NewReserveHandler() =>
        new(orders.Object, stock.Object, products.Object, unitOfWork.Object, outbox, currentUser.Object, clock);

    private static CreateSalesOrderCommand CreateCommand(params (Guid ProductId, int Quantity)[] items) =>
        new("Loja Centro", [.. items.Select(i => new SalesOrderLine { ProductId = i.ProductId, Quantity = i.Quantity })]);

    [Fact]
    public async Task CreateSalesOrder_ShouldSaveAsCreatedWithTheEventAndReserveNothing()
    {
        var item = StockWith(10);
        GivenStock(item);
        orders.Setup(o => o.NextNumberAsync(It.IsAny<CancellationToken>())).ReturnsAsync(7);

        var response = await NewCreateHandler().HandleAsync(CreateCommand((item.ProductId, 3)), Ct);

        response.Status.ShouldBe(SalesOrderStatus.Created);
        response.Number.ShouldBe(7);
        response.DocumentNumber.ShouldBe("SO-000007");
        response.CustomerName.ShouldBe("Loja Centro");
        response.CreatedBy.ShouldBe("maria");
        response.CreatedAt.ShouldBe(Now);
        response.Items.ShouldHaveSingleItem().ShouldBe(
            new SalesOrderItemResponse { ProductId = item.ProductId, Sku = "PAR-M8", ProductName = "Parafuso", Quantity = 3 });
        item.Reserved.ShouldBe(0);
        orders.Verify(o => o.Add(It.Is<SalesOrder>(s => s.Id == response.Id)), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        var created = outbox.Events.ShouldHaveSingleItem().ShouldBeOfType<SalesOrderCreated>();
        created.OrderId.ShouldBe(response.Id);
        created.OccurredAt.ShouldBe(Now);
        created.EventId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task CreateSalesOrder_WithUnknownProduct_ShouldThrowNotFoundAndSaveNothing()
    {
        var item = StockWith(10);
        GivenStock(item);
        var unknown = Guid.CreateVersion7();

        var exception = await Should.ThrowAsync<NotFoundException>(() =>
            NewCreateHandler().HandleAsync(CreateCommand((item.ProductId, 1), (unknown, 1)), Ct));

        exception.Code.ShouldBe("product.not_found");
        exception.Message.ShouldContain(unknown.ToString());
        orders.Verify(o => o.NextNumberAsync(It.IsAny<CancellationToken>()), Times.Never);
        orders.Verify(o => o.Add(It.IsAny<SalesOrder>()), Times.Never);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ShipSalesOrder_ShouldAddSaleMovementsAndSave()
    {
        var item = StockWith(10);
        var order = GivenOrder(item);

        var response = await NewShipHandler().HandleAsync(new ShipSalesOrderCommand(order.Id), Ct);

        response.Status.ShouldBe(SalesOrderStatus.Shipped);
        response.StatusChangedBy.ShouldBe("maria");
        response.StatusChangedAt.ShouldBe(Now);
        item.OnHand.ShouldBe(7);
        item.Reserved.ShouldBe(0);
        stock.Verify(
            s => s.AddMovement(It.Is<StockMovement>(m =>
                m.Type == StockMovementType.Sale && m.Quantity == -3 && m.SourceDocument == "SO-000007" && m.User == "maria")),
            Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ShipSalesOrder_WhenAlreadyShipped_ShouldNotAddMovements()
    {
        var item = StockWith(10);
        var order = GivenOrder(item);
        order.Ship([item], "expedicao", Created);

        var response = await NewShipHandler().HandleAsync(new ShipSalesOrderCommand(order.Id), Ct);

        response.Status.ShouldBe(SalesOrderStatus.Shipped);
        item.OnHand.ShouldBe(7);
        stock.Verify(s => s.AddMovement(It.IsAny<StockMovement>()), Times.Never);
    }

    [Fact]
    public async Task CancelSalesOrder_WhenReserved_ShouldReleaseAndSave()
    {
        var item = StockWith(10);
        var order = GivenOrder(item);

        var response = await NewCancelHandler().HandleAsync(new CancelSalesOrderCommand(order.Id), Ct);

        response.Status.ShouldBe(SalesOrderStatus.Cancelled);
        item.Reserved.ShouldBe(0);
        item.OnHand.ShouldBe(10);
        stock.Verify(s => s.AddMovement(It.IsAny<StockMovement>()), Times.Never);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelSalesOrder_WhenReserved_ShouldAnnounceTheStockGivenBackOnce()
    {
        var item = StockWith(10);
        var order = GivenOrder(item);

        await NewCancelHandler().HandleAsync(new CancelSalesOrderCommand(order.Id), Ct);
        await NewCancelHandler().HandleAsync(new CancelSalesOrderCommand(order.Id), Ct);

        outbox.Events.ShouldHaveSingleItem().ShouldBeOfType<StockBecameAvailable>().ProductIds.ShouldBe([item.ProductId]);
    }

    [Fact]
    public async Task CancelSalesOrder_WhenNothingWasReserved_ShouldAnnounceNothing()
    {
        var order = GivenOrder(StockWith(0));

        await NewCancelHandler().HandleAsync(new CancelSalesOrderCommand(order.Id), Ct);

        outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReserveSalesOrder_AfterInbound_ShouldReserveAndSave()
    {
        var item = StockWith(0);
        var order = GivenOrder(item);
        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        item.Receive(5, "estoquista", Created);

        var response = await NewReserveHandler().HandleAsync(new ReserveSalesOrderCommand(order.Id), Ct);

        response.Status.ShouldBe(SalesOrderStatus.Reserved);
        item.Reserved.ShouldBe(3);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetSalesOrder_ShouldReturnTheOrder()
    {
        var item = StockWith(10);
        var order = GivenOrder(item);

        var response = await new GetSalesOrderHandler(orders.Object, products.Object).HandleAsync(new GetSalesOrderQuery(order.Id), Ct);

        response.Id.ShouldBe(order.Id);
        response.Status.ShouldBe(SalesOrderStatus.Reserved);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("ship")]
    [InlineData("cancel")]
    [InlineData("reserve")]
    public async Task Handlers_ShouldNameTheProductsInTheOrderOfTheSku(string action)
    {
        var nut = StockWith(10, "POR-M8", "Porca");
        var bolt = StockWith(10, "PAR-M8", "Parafuso");
        GivenStock(nut, bolt);
        var order = SalesOrder.Create(7, "Loja Centro", [(nut.ProductId, 1), (bolt.ProductId, 2)], "vendedor", Created);
        order.Reserve([nut, bolt], "vendedor", Created);
        orders.Setup(o => o.GetByIdAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);

        var response = await HandleAsync(action, order.Id);

        response.Items.Select(i => (i.Sku, i.ProductName, i.Quantity)).ShouldBe([("PAR-M8", "Parafuso", 2), ("POR-M8", "Porca", 1)]);
    }

    private Task<SalesOrderResponse> HandleAsync(string action, Guid id) => action switch
    {
        "get" => new GetSalesOrderHandler(orders.Object, products.Object).HandleAsync(new GetSalesOrderQuery(id), Ct),
        "ship" => NewShipHandler().HandleAsync(new ShipSalesOrderCommand(id), Ct),
        "cancel" => NewCancelHandler().HandleAsync(new CancelSalesOrderCommand(id), Ct),
        _ => NewReserveHandler().HandleAsync(new ReserveSalesOrderCommand(id), Ct),
    };

    [Theory]
    [InlineData("get")]
    [InlineData("ship")]
    [InlineData("cancel")]
    [InlineData("reserve")]
    public async Task Handlers_WithUnknownOrder_ShouldThrowNotFound(string action)
    {
        var id = Guid.CreateVersion7();

        var exception = await Should.ThrowAsync<NotFoundException>(() => HandleAsync(action, id));

        exception.Code.ShouldBe("sales_order.not_found");
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReserveSalesOrder_ShouldPublishTheAvailableBalanceBeforeAndAfter()
    {
        var item = StockWith(10);
        var order = GivenOrder(item, reserve: false);

        await NewReserveHandler().HandleAsync(new ReserveSalesOrderCommand(order.Id), Ct);

        var changed = outbox.Events.ShouldHaveSingleItem().ShouldBeOfType<StockLevelChanged>();
        changed.OccurredAt.ShouldBe(Now);
        changed.Changes.ShouldBe([new StockLevelChange(item.ProductId, 10, 7)]);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(1, false)]
    public async Task ReserveSalesOrder_WhenNothingIsReserved_ShouldPublishNothing(int onHand, bool alreadyReserved)
    {
        var order = GivenOrder(StockWith(onHand), alreadyReserved);

        await NewReserveHandler().HandleAsync(new ReserveSalesOrderCommand(order.Id), Ct);

        outbox.Events.ShouldBeEmpty();
    }
}
