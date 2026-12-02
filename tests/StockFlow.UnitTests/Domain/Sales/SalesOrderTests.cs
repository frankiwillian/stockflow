using StockFlow.Domain.Common;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Domain.Sales;

public class SalesOrderTests
{
    private const string User = "vendedor@stockflow";
    private const string Customer = "Loja Centro";
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(2);

    private static StockItem StockWith(int onHand)
    {
        var item = StockItem.Create(Guid.CreateVersion7());
        if (onHand > 0)
        {
            item.Receive(onHand, User, Now);
        }

        return item;
    }

    private static SalesOrder NewOrder(params (Guid ProductId, int Quantity)[] items) =>
        SalesOrder.Create(42, Customer, items, User, Now);

    /// <summary>An order of 3 units of one product, taken to the given status.</summary>
    private static (SalesOrder Order, StockItem Stock) OrderIn(SalesOrderStatus status)
    {
        var stock = StockWith(status is SalesOrderStatus.AwaitingStock ? 0 : 10);
        var order = NewOrder((stock.ProductId, 3));

        switch (status)
        {
            case SalesOrderStatus.AwaitingStock or SalesOrderStatus.Reserved:
                order.Reserve([stock], User, Now);
                break;
            case SalesOrderStatus.Shipped:
                order.Reserve([stock], User, Now);
                order.Ship([stock], User, Now);
                break;
            case SalesOrderStatus.Cancelled:
                order.Cancel([stock], User, Now);
                break;
        }

        order.Status.ShouldBe(status);
        return (order, stock);
    }

    [Fact]
    public void Create_ShouldStartAsCreatedWithItemsAndAudit()
    {
        var productA = Guid.CreateVersion7();
        var productB = Guid.CreateVersion7();

        var order = SalesOrder.Create(42, "  Loja Centro  ", [(productA, 3), (productB, 1)], "  " + User + "  ", Now);

        order.Id.ShouldNotBe(Guid.Empty);
        order.Number.ShouldBe(42);
        order.DocumentNumber.ShouldBe("SO-000042");
        order.CustomerName.ShouldBe(Customer);
        order.Status.ShouldBe(SalesOrderStatus.Created);
        order.Items.Select(i => (i.ProductId, i.Quantity)).ShouldBe([(productA, 3), (productB, 1)]);
        order.CreatedAt.ShouldBe(Now);
        order.CreatedBy.ShouldBe(User);
        order.StatusChangedAt.ShouldBe(Now);
        order.StatusChangedBy.ShouldBe(User);
    }

    [Fact]
    public void Create_WithoutItems_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() => NewOrder());

        exception.Code.ShouldBe("sales_order.no_items");
    }

    [Fact]
    public void Create_WithMaxItems_ShouldSucceed()
    {
        var items = Enumerable.Range(0, SalesOrder.MaxItems).Select(_ => (Guid.CreateVersion7(), 1)).ToArray();

        NewOrder(items).Items.Count.ShouldBe(SalesOrder.MaxItems);
    }

    [Fact]
    public void Create_WithTooManyItems_ShouldThrow()
    {
        var items = Enumerable.Range(0, SalesOrder.MaxItems + 1).Select(_ => (Guid.CreateVersion7(), 1)).ToArray();

        var exception = Should.Throw<DomainException>(() => NewOrder(items));

        exception.Code.ShouldBe("sales_order.too_many_items");
    }

    [Fact]
    public void Create_WithDuplicateProduct_ShouldThrow()
    {
        var product = Guid.CreateVersion7();

        var exception = Should.Throw<DomainException>(() => NewOrder((product, 1), (product, 2)));

        exception.Code.ShouldBe("sales_order.duplicate_product");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveQuantity_ShouldThrow(int quantity)
    {
        var exception = Should.Throw<DomainException>(() => NewOrder((Guid.CreateVersion7(), quantity)));

        exception.Code.ShouldBe("sales_order.invalid_quantity");
    }

    [Fact]
    public void Create_WithEmptyProduct_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() => NewOrder((Guid.Empty, 1)));

        exception.Code.ShouldBe("sales_order.invalid_product");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutCustomer_ShouldThrow(string? customer)
    {
        var exception = Should.Throw<DomainException>(() =>
            SalesOrder.Create(42, customer!, [(Guid.CreateVersion7(), 1)], User, Now));

        exception.Code.ShouldBe("sales_order.invalid_customer");
    }

    [Fact]
    public void Create_WithTooLongCustomer_ShouldThrow()
    {
        var customer = new string('c', SalesOrder.CustomerNameMaxLength + 1);

        var exception = Should.Throw<DomainException>(() =>
            SalesOrder.Create(42, customer, [(Guid.CreateVersion7(), 1)], User, Now));

        exception.Code.ShouldBe("sales_order.invalid_customer");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveNumber_ShouldThrow(int number) =>
        Should.Throw<ArgumentOutOfRangeException>(() =>
            SalesOrder.Create(number, Customer, [(Guid.CreateVersion7(), 1)], User, Now));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutUser_ShouldThrow(string? user)
    {
        var exception = Should.Throw<DomainException>(() =>
            SalesOrder.Create(42, Customer, [(Guid.CreateVersion7(), 1)], user!, Now));

        exception.Code.ShouldBe("sales_order.invalid_user");
    }

    [Fact]
    public void Create_WithDefaultDate_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() =>
            SalesOrder.Create(42, Customer, [(Guid.CreateVersion7(), 1)], User, default));

        exception.Code.ShouldBe("sales_order.invalid_date");
    }

    [Fact]
    public void Reserve_WithStockForAllItems_ShouldReserveAllAndBecomeReserved()
    {
        var stockA = StockWith(10);
        var stockB = StockWith(2);
        var order = NewOrder((stockA.ProductId, 3), (stockB.ProductId, 2));

        order.Reserve([stockA, stockB], "estoquista", Later);

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        order.StatusChangedAt.ShouldBe(Later);
        order.StatusChangedBy.ShouldBe("estoquista");
        stockA.Reserved.ShouldBe(3);
        stockB.Reserved.ShouldBe(2);
        stockA.OnHand.ShouldBe(10);
        stockB.Available.ShouldBe(0);
    }

    [Fact]
    public void Reserve_WhenAnyItemIsShort_ShouldReserveNothingAndAwaitStock()
    {
        var stockA = StockWith(10);
        var stockB = StockWith(1);
        var order = NewOrder((stockA.ProductId, 3), (stockB.ProductId, 2));

        order.Reserve([stockA, stockB], User, Later);

        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        order.StatusChangedAt.ShouldBe(Later);
        stockA.Reserved.ShouldBe(0);
        stockB.Reserved.ShouldBe(0);
    }

    [Fact]
    public void Reserve_ShouldCountStockReservedByOtherOrders()
    {
        var stock = StockWith(5);
        NewOrder((stock.ProductId, 4)).Reserve([stock], User, Now);
        var order = NewOrder((stock.ProductId, 2));

        order.Reserve([stock], User, Later);

        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        stock.Reserved.ShouldBe(4);
    }

    [Fact]
    public void Reserve_FromAwaitingStock_AfterInbound_ShouldBecomeReserved()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.AwaitingStock);
        stock.Receive(3, User, Now);

        order.Reserve([stock], User, Later);

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        order.StatusChangedAt.ShouldBe(Later);
        stock.Reserved.ShouldBe(3);
    }

    [Fact]
    public void Reserve_FromAwaitingStock_StillShort_ShouldChangeNothing()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.AwaitingStock);
        stock.Receive(2, User, Now);

        order.Reserve([stock], "outro", Later);

        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        order.StatusChangedAt.ShouldBe(Now);
        order.StatusChangedBy.ShouldBe(User);
        stock.Reserved.ShouldBe(0);
    }

    [Fact]
    public void Reserve_WhenAlreadyReserved_ShouldDoNothing()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Reserved);

        order.Reserve([stock], "outro", Later);

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        order.StatusChangedAt.ShouldBe(Now);
        stock.Reserved.ShouldBe(3);
    }

    [Theory]
    [InlineData(SalesOrderStatus.Shipped)]
    [InlineData(SalesOrderStatus.Cancelled)]
    public void Reserve_WhenShippedOrCancelled_ShouldThrow(SalesOrderStatus status)
    {
        var (order, stock) = OrderIn(status);
        var reservedBefore = stock.Reserved;

        var exception = Should.Throw<DomainException>(() => order.Reserve([stock], User, Later));

        exception.Code.ShouldBe("sales_order.invalid_status");
        order.Status.ShouldBe(status);
        stock.Reserved.ShouldBe(reservedBefore);
    }

    [Fact]
    public void Reserve_WithoutUser_ShouldThrowAndReserveNothing()
    {
        var stock = StockWith(10);
        var order = NewOrder((stock.ProductId, 3));

        var exception = Should.Throw<DomainException>(() => order.Reserve([stock], " ", Later));

        exception.Code.ShouldBe("sales_order.invalid_user");
        order.Status.ShouldBe(SalesOrderStatus.Created);
        stock.Reserved.ShouldBe(0);
    }

    [Fact]
    public void Reserve_WithoutTheStockOfAnItem_ShouldThrow()
    {
        var stock = StockWith(10);
        var order = NewOrder((stock.ProductId, 3), (Guid.CreateVersion7(), 1));

        Should.Throw<ArgumentException>(() => order.Reserve([stock], User, Later));

        order.Status.ShouldBe(SalesOrderStatus.Created);
        stock.Reserved.ShouldBe(0);
    }

    [Fact]
    public void Ship_WhenReserved_ShouldIssueSaleMovementsAndReleaseReservation()
    {
        var stockA = StockWith(10);
        var stockB = StockWith(5);
        var order = NewOrder((stockA.ProductId, 3), (stockB.ProductId, 5));
        order.Reserve([stockA, stockB], User, Now);

        var movements = order.Ship([stockA, stockB], "expedicao", Later);

        order.Status.ShouldBe(SalesOrderStatus.Shipped);
        order.StatusChangedAt.ShouldBe(Later);
        order.StatusChangedBy.ShouldBe("expedicao");
        stockA.OnHand.ShouldBe(7);
        stockA.Reserved.ShouldBe(0);
        stockB.OnHand.ShouldBe(0);
        stockB.Reserved.ShouldBe(0);
        movements.Select(m => (m.ProductId, m.Type, m.Quantity)).ShouldBe(
            [(stockA.ProductId, StockMovementType.Sale, -3), (stockB.ProductId, StockMovementType.Sale, -5)]);
    }

    [Fact]
    public void Ship_ShouldReferenceTheOrderNumberAndRecordUserAndDate()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Reserved);

        var movement = order.Ship([stock], "expedicao", Later).ShouldHaveSingleItem();

        movement.SourceDocument.ShouldBe("SO-000042");
        movement.User.ShouldBe("expedicao");
        movement.OccurredAt.ShouldBe(Later);
        movement.StockItemId.ShouldBe(stock.Id);
    }

    [Fact]
    public void Ship_WhenAlreadyShipped_ShouldNotIssueAgain()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Shipped);

        var movements = order.Ship([stock], "outro", Later);

        movements.ShouldBeEmpty();
        order.Status.ShouldBe(SalesOrderStatus.Shipped);
        order.StatusChangedAt.ShouldBe(Now);
        stock.OnHand.ShouldBe(7);
    }

    [Theory]
    [InlineData(SalesOrderStatus.Created)]
    [InlineData(SalesOrderStatus.AwaitingStock)]
    [InlineData(SalesOrderStatus.Cancelled)]
    public void Ship_WhenNotReserved_ShouldThrowAndKeepStock(SalesOrderStatus status)
    {
        var (order, stock) = OrderIn(status);
        var onHandBefore = stock.OnHand;

        var exception = Should.Throw<DomainException>(() => order.Ship([stock], User, Later));

        exception.Code.ShouldBe("sales_order.invalid_status");
        order.Status.ShouldBe(status);
        stock.OnHand.ShouldBe(onHandBefore);
    }

    [Fact]
    public void Ship_WithoutUser_ShouldThrowAndKeepStock()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Reserved);

        var exception = Should.Throw<DomainException>(() => order.Ship([stock], " ", Later));

        exception.Code.ShouldBe("sales_order.invalid_user");
        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        stock.OnHand.ShouldBe(10);
        stock.Reserved.ShouldBe(3);
    }

    [Fact]
    public void Ship_WhenAReservationIsMissing_ShouldThrowAndKeepAllStock()
    {
        var stockA = StockWith(10);
        var stockB = StockWith(10);
        var order = NewOrder((stockA.ProductId, 3), (stockB.ProductId, 4));
        order.Reserve([stockA, stockB], User, Now);
        stockB.Release(4); // Corrupted data: the reservation of the second item is gone.

        var exception = Should.Throw<DomainException>(() => order.Ship([stockA, stockB], User, Later));

        exception.Code.ShouldBe("stock.insufficient_reserved");
        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        stockA.OnHand.ShouldBe(10);
        stockA.Reserved.ShouldBe(3);
        stockB.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Ship_WithoutTheStockOfAnItem_ShouldThrowAndKeepStock()
    {
        var stockA = StockWith(10);
        var stockB = StockWith(10);
        var order = NewOrder((stockA.ProductId, 3), (stockB.ProductId, 4));
        order.Reserve([stockA, stockB], User, Now);

        Should.Throw<ArgumentException>(() => order.Ship([stockA], User, Later));

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        stockA.OnHand.ShouldBe(10);
        stockA.Reserved.ShouldBe(3);
    }

    [Fact]
    public void Cancel_WhenAReservationIsMissing_ShouldThrowAndKeepAllReservations()
    {
        var stockA = StockWith(10);
        var stockB = StockWith(10);
        var order = NewOrder((stockA.ProductId, 3), (stockB.ProductId, 4));
        order.Reserve([stockA, stockB], User, Now);
        stockB.Release(4); // Corrupted data: the reservation of the second item is gone.

        var exception = Should.Throw<DomainException>(() => order.Cancel([stockA, stockB], User, Later));

        exception.Code.ShouldBe("stock.insufficient_reserved");
        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        stockA.Reserved.ShouldBe(3);
    }

    [Fact]
    public void Cancel_WhenReserved_WithoutTheStockOfAnItem_ShouldThrowAndKeepReservations()
    {
        var stockA = StockWith(10);
        var stockB = StockWith(10);
        var order = NewOrder((stockA.ProductId, 3), (stockB.ProductId, 4));
        order.Reserve([stockA, stockB], User, Now);

        Should.Throw<ArgumentException>(() => order.Cancel([stockA], User, Later));

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        stockA.Reserved.ShouldBe(3);
    }

    [Fact]
    public void Cancel_WhenReserved_ShouldReleaseReservation()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Reserved);

        order.Cancel([stock], "gerente", Later);

        order.Status.ShouldBe(SalesOrderStatus.Cancelled);
        order.StatusChangedAt.ShouldBe(Later);
        order.StatusChangedBy.ShouldBe("gerente");
        stock.Reserved.ShouldBe(0);
        stock.OnHand.ShouldBe(10);
    }

    [Theory]
    [InlineData(SalesOrderStatus.Created)]
    [InlineData(SalesOrderStatus.AwaitingStock)]
    public void Cancel_WhenNothingIsReserved_ShouldNotTouchStock(SalesOrderStatus status)
    {
        var (order, stock) = OrderIn(status);
        stock.Receive(5, User, Now);
        NewOrder((stock.ProductId, 2)).Reserve([stock], User, Now);

        order.Cancel([stock], User, Later);

        order.Status.ShouldBe(SalesOrderStatus.Cancelled);
        stock.Reserved.ShouldBe(2);
    }

    [Fact]
    public void Cancel_WhenAlreadyCancelled_ShouldDoNothing()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Cancelled);

        order.Cancel([stock], "outro", Later);

        order.Status.ShouldBe(SalesOrderStatus.Cancelled);
        order.StatusChangedAt.ShouldBe(Now);
        order.StatusChangedBy.ShouldBe(User);
    }

    [Fact]
    public void Cancel_WhenShipped_ShouldThrow()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Shipped);

        var exception = Should.Throw<DomainException>(() => order.Cancel([stock], User, Later));

        exception.Code.ShouldBe("sales_order.invalid_status");
        order.Status.ShouldBe(SalesOrderStatus.Shipped);
    }

    [Fact]
    public void Cancel_WithoutUser_ShouldThrowAndKeepReservation()
    {
        var (order, stock) = OrderIn(SalesOrderStatus.Reserved);

        var exception = Should.Throw<DomainException>(() => order.Cancel([stock], " ", Later));

        exception.Code.ShouldBe("sales_order.invalid_user");
        order.Status.ShouldBe(SalesOrderStatus.Reserved);
        stock.Reserved.ShouldBe(3);
    }
}
