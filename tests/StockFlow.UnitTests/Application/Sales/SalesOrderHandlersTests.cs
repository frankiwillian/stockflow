using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application.Sales;

public class SalesOrderHandlersTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = Created.AddHours(3);

    private readonly Mock<ISalesOrderRepository> orders = new();
    private readonly Mock<IStockRepository> stock = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly Mock<ICurrentUser> currentUser = new();
    private readonly FixedTimeProvider clock = new(Now);

    public SalesOrderHandlersTests() => currentUser.Setup(u => u.Name).Returns("maria");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StockItem StockWith(int onHand)
    {
        var item = StockItem.Create(Guid.CreateVersion7());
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
        new(orders.Object, stock.Object, unitOfWork.Object, currentUser.Object, clock);

    private ShipSalesOrderHandler NewShipHandler() =>
        new(orders.Object, stock.Object, unitOfWork.Object, currentUser.Object, clock);

    private CancelSalesOrderHandler NewCancelHandler() =>
        new(orders.Object, stock.Object, unitOfWork.Object, currentUser.Object, clock);

    private ReserveSalesOrderHandler NewReserveHandler() =>
        new(orders.Object, stock.Object, unitOfWork.Object, currentUser.Object, clock);

    private static CreateSalesOrderCommand CreateCommand(params (Guid ProductId, int Quantity)[] items) =>
        new("Loja Centro", [.. items.Select(i => new SalesOrderLine { ProductId = i.ProductId, Quantity = i.Quantity })]);

    [Fact]
    public async Task CreateSalesOrder_WithStock_ShouldReserveAndSaveAsReserved()
    {
        var item = StockWith(10);
        GivenStock(item);
        orders.Setup(o => o.NextNumberAsync(It.IsAny<CancellationToken>())).ReturnsAsync(7);

        var response = await NewCreateHandler().HandleAsync(CreateCommand((item.ProductId, 3)), Ct);

        response.Status.ShouldBe(SalesOrderStatus.Reserved);
        response.Number.ShouldBe(7);
        response.DocumentNumber.ShouldBe("SO-000007");
        response.CustomerName.ShouldBe("Loja Centro");
        response.CreatedBy.ShouldBe("maria");
        response.CreatedAt.ShouldBe(Now);
        response.Items.ShouldHaveSingleItem().ShouldBe(new SalesOrderLine { ProductId = item.ProductId, Quantity = 3 });
        item.Reserved.ShouldBe(3);
        orders.Verify(o => o.Add(It.Is<SalesOrder>(s => s.Id == response.Id)), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateSalesOrder_WithoutStock_ShouldSaveAsAwaitingStock()
    {
        var withStock = StockWith(10);
        var withoutStock = StockWith(1);
        GivenStock(withStock, withoutStock);
        orders.Setup(o => o.NextNumberAsync(It.IsAny<CancellationToken>())).ReturnsAsync(8);

        var response = await NewCreateHandler().HandleAsync(
            CreateCommand((withStock.ProductId, 3), (withoutStock.ProductId, 2)), Ct);

        response.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        withStock.Reserved.ShouldBe(0);
        withoutStock.Reserved.ShouldBe(0);
        orders.Verify(o => o.Add(It.IsAny<SalesOrder>()), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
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

        var response = await new GetSalesOrderHandler(orders.Object).HandleAsync(new GetSalesOrderQuery(order.Id), Ct);

        response.Id.ShouldBe(order.Id);
        response.Status.ShouldBe(SalesOrderStatus.Reserved);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("ship")]
    [InlineData("cancel")]
    [InlineData("reserve")]
    public async Task Handlers_WithUnknownOrder_ShouldThrowNotFound(string action)
    {
        var id = Guid.CreateVersion7();
        Func<Task<SalesOrderResponse>> handle = action switch
        {
            "get" => () => new GetSalesOrderHandler(orders.Object).HandleAsync(new GetSalesOrderQuery(id), Ct),
            "ship" => () => NewShipHandler().HandleAsync(new ShipSalesOrderCommand(id), Ct),
            "cancel" => () => NewCancelHandler().HandleAsync(new CancelSalesOrderCommand(id), Ct),
            _ => () => NewReserveHandler().HandleAsync(new ReserveSalesOrderCommand(id), Ct),
        };

        var exception = await Should.ThrowAsync<NotFoundException>(handle);

        exception.Code.ShouldBe("sales_order.not_found");
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
