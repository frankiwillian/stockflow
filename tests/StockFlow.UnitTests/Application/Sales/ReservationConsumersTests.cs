using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application.Sales;

public class ReservationConsumersTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = Created.AddSeconds(2);

    private readonly Mock<ISalesOrderRepository> orders = new();
    private readonly Mock<IStockRepository> stock = new();
    private readonly Mock<ICurrentUser> currentUser = new();
    private readonly FixedTimeProvider clock = new(Now);
    private readonly RecordingOutbox outbox = new();
    private int nextNumber = 1;

    public ReservationConsumersTests() => currentUser.Setup(u => u.Name).Returns("system");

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

    private SalesOrder NewOrder(params (StockItem Item, int Quantity)[] lines) =>
        SalesOrder.Create(nextNumber++, "Loja Centro", lines.Select(l => (l.Item.ProductId, l.Quantity)), "vendedor", Created);

    private Task ConsumeCreatedAsync(SalesOrder order)
    {
        orders.Setup(o => o.GetByIdAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        return new ReserveCreatedOrder(orders.Object, stock.Object, outbox, currentUser.Object, clock)
            .ConsumeAsync(new SalesOrderCreated(Guid.CreateVersion7(), Created, order.Id), Ct);
    }

    private Task ConsumeStockAsync(StockItem arrived, params SalesOrder[] pending)
    {
        orders.Setup(o => o.ListPendingReservationAsync(
                It.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { arrived.ProductId })),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(pending);
        return new ReservePendingOrders(orders.Object, stock.Object, outbox, currentUser.Object, clock)
            .ConsumeAsync(new StockBecameAvailable(Guid.CreateVersion7(), Created, [arrived.ProductId]), Ct);
    }

    [Fact]
    public async Task OrderCreated_WithStock_ShouldReserve()
    {
        var item = StockWith(10);
        GivenStock(item);
        var order = NewOrder((item, 3));

        await ConsumeCreatedAsync(order);

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        order.StatusChangedBy.ShouldBe("system");
        order.StatusChangedAt.ShouldBe(Now);
        item.Reserved.ShouldBe(3);
    }

    [Fact]
    public async Task OrderCreated_WhenAnyItemIsShort_ShouldReserveNothingAndAwaitStock()
    {
        var enough = StockWith(10);
        var scarce = StockWith(1);
        GivenStock(enough, scarce);
        var order = NewOrder((enough, 3), (scarce, 2));

        await ConsumeCreatedAsync(order);

        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        enough.Reserved.ShouldBe(0);
        scarce.Reserved.ShouldBe(0);
    }

    [Theory]
    [InlineData(SalesOrderStatus.Cancelled)]
    [InlineData(SalesOrderStatus.Shipped)]
    [InlineData(SalesOrderStatus.Reserved)]
    public async Task OrderCreated_WhenTheOrderAlreadyMovedOn_ShouldChangeNothing(SalesOrderStatus status)
    {
        // A person may cancel, or reserve by hand, before the event arrives. It is not an error to retry.
        var item = StockWith(10);
        GivenStock(item);
        var order = NewOrder((item, 3));
        if (status is SalesOrderStatus.Cancelled)
        {
            order.Cancel([item], "vendedor", Created);
        }
        else
        {
            order.Reserve([item], "vendedor", Created);
            if (status is SalesOrderStatus.Shipped)
            {
                order.Ship([item], "vendedor", Created);
            }
        }

        var reserved = item.Reserved;

        await ConsumeCreatedAsync(order);

        order.Status.ShouldBe(status);
        order.StatusChangedBy.ShouldBe("vendedor");
        item.Reserved.ShouldBe(reserved);
    }

    [Fact]
    public async Task StockAvailable_ShouldServeInOrderAndSkipWhatDoesNotFit()
    {
        var item = StockWith(8);
        GivenStock(item);
        var first = NewOrder((item, 5));
        var tooBig = NewOrder((item, 10));
        var small = NewOrder((item, 3));
        var late = NewOrder((item, 1));

        await ConsumeStockAsync(item, first, tooBig, small, late);

        first.Status.ShouldBe(SalesOrderStatus.Reserved);
        tooBig.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        small.Status.ShouldBe(SalesOrderStatus.Reserved);
        late.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        item.Available.ShouldBe(0);
    }

    [Fact]
    public async Task StockAvailable_ShouldConsiderTheOtherProductsOfEachOrder()
    {
        var arrived = StockWith(5);
        var missing = StockWith(0);
        GivenStock(arrived, missing);
        var order = NewOrder((arrived, 1), (missing, 1));

        await ConsumeStockAsync(arrived, order);

        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        arrived.Reserved.ShouldBe(0);
    }

    [Fact]
    public async Task StockAvailable_WithNoPendingOrder_ShouldDoNothing()
    {
        var item = StockWith(5);
        GivenStock(item);

        await ConsumeStockAsync(item);

        item.Reserved.ShouldBe(0);
    }

    [Fact]
    public async Task OrderCreated_WhenReserved_ShouldPublishTheBalanceOfItsProducts()
    {
        var first = StockWith(10);
        var second = StockWith(5);
        GivenStock(first, second);

        await ConsumeCreatedAsync(NewOrder((first, 3), (second, 5)));

        outbox.Events.ShouldHaveSingleItem().ShouldBeOfType<StockLevelChanged>().Changes.ShouldBe(
            [new StockLevelChange(first.ProductId, 10, 7), new StockLevelChange(second.ProductId, 5, 0)], ignoreOrder: true);
    }

    [Fact]
    public async Task OrderCreated_WhenItAwaitsStock_ShouldPublishNothing()
    {
        var item = StockWith(1);
        GivenStock(item);

        await ConsumeCreatedAsync(NewOrder((item, 2)));

        outbox.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task StockAvailable_WithSeveralOrders_ShouldPublishOneChangePerProduct()
    {
        // The reorder point can be between the balances of two orders: only the first and the last one matter.
        var item = StockWith(10);
        var untouched = StockWith(1);
        GivenStock(item, untouched);

        await ConsumeStockAsync(item, NewOrder((item, 3)), NewOrder((item, 4)), NewOrder((item, 1), (untouched, 2)));

        outbox.Events.ShouldHaveSingleItem().ShouldBeOfType<StockLevelChanged>()
            .Changes.ShouldBe([new StockLevelChange(item.ProductId, 10, 3)]);
    }
}
