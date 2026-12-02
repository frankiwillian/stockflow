using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Products;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Persistence;

public class PersistenceTests(SqlServerFixture database)
{
    private const string User = "operador@stockflow";
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 30, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Sku UniqueSku() => Sku.Create($"IT-{Guid.NewGuid():N}"[..15]);

    private static Product NewProduct() => Product.Create(UniqueSku(), "Parafuso sextavado M8", 1.25m, 7);

    private async Task<Product> SaveProductAsync()
    {
        var product = NewProduct();
        await using var context = database.CreateContext();
        context.Products.Add(product);
        await context.SaveChangesAsync(Ct);
        return product;
    }

    private async Task<StockItem> SaveStockItemAsync(int onHand)
    {
        var product = await SaveProductAsync();
        var item = StockItem.Create(product.Id);
        await using var context = database.CreateContext();
        context.StockItems.Add(item);
        if (onHand > 0)
        {
            context.StockMovements.Add(item.Receive(onHand, User, Now));
        }

        await context.SaveChangesAsync(Ct);
        return item;
    }

    [Fact]
    public async Task Migrations_ShouldMatchModel()
    {
        await using var context = database.CreateContext();

        context.Database.HasPendingModelChanges().ShouldBeFalse("the model changed without a new migration");
    }

    private static void ShouldBeUniqueIndexViolation(DbUpdateException exception)
    {
        var sql = exception.InnerException.ShouldBeOfType<SqlException>();
        sql.Number.ShouldBeOneOf(2601, 2627);
    }

    [Fact]
    public async Task Product_RoundTrip_ShouldPersistAllFields()
    {
        var product = Product.Create(
            UniqueSku(), "Parafuso sextavado M8", 1.2345m, 7, ServiceLevel.FromPercentage(97.5m), packMultiple: 50, manualDailyDemand: 12.5m);
        await using (var context = database.CreateContext())
        {
            context.Products.Add(product);
            await context.SaveChangesAsync(Ct);
        }

        await using var readContext = database.CreateContext();
        var loaded = await readContext.Products.SingleAsync(p => p.Id == product.Id, Ct);

        loaded.Sku.ShouldBe(product.Sku);
        loaded.Name.ShouldBe(product.Name);
        loaded.UnitCost.ShouldBe(1.2345m);
        loaded.LeadTimeDays.ShouldBe(7);
        loaded.ServiceLevel.ShouldBe(ServiceLevel.FromPercentage(97.5m));
        loaded.ServiceLevel.Z.ShouldBe(1.96m);
        loaded.PackMultiple.ShouldBe(50);
        loaded.ManualDailyDemand.ShouldBe(12.5m);
    }

    [Fact]
    public async Task Product_QueryBySku_ShouldUseValueObject()
    {
        var product = await SaveProductAsync();

        await using var context = database.CreateContext();
        var found = await context.Products.AnyAsync(p => p.Sku == product.Sku, Ct);

        found.ShouldBeTrue();
    }

    [Fact]
    public async Task Product_WithDuplicateSku_ShouldBeRejected()
    {
        var existing = await SaveProductAsync();

        await using var context = database.CreateContext();
        context.Products.Add(Product.Create(existing.Sku, "Outro produto", 2m, 3));

        ShouldBeUniqueIndexViolation(await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct)));
    }

    [Fact]
    public async Task StockItem_WithMovements_ShouldPersistInOneSaveChanges()
    {
        var product = await SaveProductAsync();
        var item = StockItem.Create(product.Id);

        await using (var context = database.CreateContext())
        {
            context.StockItems.Add(item);
            context.StockMovements.Add(item.Receive(20, User, Now, sourceDocument: "NF-1001"));
            context.StockMovements.Add(item.Issue(5, User, Now.AddMinutes(1)));
            context.StockMovements.Add(item.Adjust(-2, User, Now.AddMinutes(2), "Avaria"));
            await context.SaveChangesAsync(Ct);
        }

        await using var readContext = database.CreateContext();
        var loaded = await readContext.StockItems.SingleAsync(i => i.Id == item.Id, Ct);
        var movements = await readContext.StockMovements
            .Where(m => m.StockItemId == item.Id)
            .OrderBy(m => m.OccurredAt)
            .ToListAsync(Ct);

        loaded.OnHand.ShouldBe(13);
        loaded.Available.ShouldBe(13);
        movements.Select(m => m.Type).ShouldBe([StockMovementType.Inbound, StockMovementType.Outbound, StockMovementType.Adjustment]);
        movements.Select(m => m.BalanceAfter).ShouldBe([20, 15, 13]);
        movements[0].SourceDocument.ShouldBe("NF-1001");
        movements[2].Reason.ShouldBe("Avaria");
        movements.ShouldAllBe(m => m.ProductId == product.Id && m.User == User);
    }

    [Fact]
    public async Task StockItem_WithDuplicateProduct_ShouldBeRejected()
    {
        var existing = await SaveStockItemAsync(onHand: 0);

        await using var context = database.CreateContext();
        context.StockItems.Add(StockItem.Create(existing.ProductId));

        ShouldBeUniqueIndexViolation(await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct)));
    }

    [Fact]
    public async Task StockItem_ConcurrentUpdate_ShouldThrowConcurrencyException()
    {
        var item = await SaveStockItemAsync(onHand: 10);

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstCopy = await first.StockItems.SingleAsync(i => i.Id == item.Id, Ct);
        var secondCopy = await second.StockItems.SingleAsync(i => i.Id == item.Id, Ct);

        first.StockMovements.Add(firstCopy.Issue(8, User, Now));
        await first.SaveChangesAsync(Ct);

        // The second copy still sees 10 on hand, so the domain allows it; the rowversion must not.
        second.StockMovements.Add(secondCopy.Issue(8, User, Now));
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));

        await using var readContext = database.CreateContext();
        (await readContext.StockItems.SingleAsync(i => i.Id == item.Id, Ct)).OnHand.ShouldBe(2);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public async Task StockItem_ReservedOutsideOnHand_ShouldBeRejectedByDatabase(int reserved)
    {
        var item = await SaveStockItemAsync(onHand: 3);

        await using var context = database.CreateContext();

        var exception = await Should.ThrowAsync<SqlException>(() =>
            context.StockItems.Where(i => i.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.Reserved, reserved), Ct));

        exception.Message.ShouldContain("CK_StockItems_Reserved_WithinOnHand");
    }

    [Fact]
    public async Task SalesOrder_RoundTrip_ShouldPersistItemsStatusAndReservation()
    {
        var itemA = await SaveStockItemAsync(onHand: 10);
        var itemB = await SaveStockItemAsync(onHand: 4);
        SalesOrder order;

        await using (var context = database.CreateContext())
        {
            var stock = await context.StockItems.Where(i => i.Id == itemA.Id || i.Id == itemB.Id).ToListAsync(Ct);
            order = SalesOrder.Create(
                await NextOrderNumberAsync(context),
                "Loja Centro",
                [(itemA.ProductId, 3), (itemB.ProductId, 4)],
                User,
                Now);
            order.Reserve(stock, User, Now);
            context.SalesOrders.Add(order);
            await context.SaveChangesAsync(Ct);
        }

        await using var readContext = database.CreateContext();
        var loaded = await readContext.SalesOrders.SingleAsync(o => o.Id == order.Id, Ct);
        var reserved = await readContext.StockItems
            .Where(i => i.Id == itemA.Id || i.Id == itemB.Id)
            .ToDictionaryAsync(i => i.ProductId, i => i.Reserved, Ct);

        loaded.Number.ShouldBe(order.Number);
        loaded.CustomerName.ShouldBe("Loja Centro");
        loaded.Status.ShouldBe(SalesOrderStatus.Reserved);
        loaded.CreatedAt.ShouldBe(Now);
        loaded.CreatedBy.ShouldBe(User);
        loaded.Items.Select(i => (i.ProductId, i.Quantity)).OrderBy(i => i.Quantity)
            .ShouldBe([(itemA.ProductId, 3), (itemB.ProductId, 4)]);
        reserved[itemA.ProductId].ShouldBe(3);
        reserved[itemB.ProductId].ShouldBe(4);
    }

    [Fact]
    public async Task SalesOrder_NumberSequence_ShouldGiveIncreasingNumbers()
    {
        await using var context = database.CreateContext();

        var first = await NextOrderNumberAsync(context);
        var second = await NextOrderNumberAsync(context);

        first.ShouldBeGreaterThan(0);
        second.ShouldBeGreaterThan(first);
    }

    [Fact]
    public async Task SalesOrder_WithDuplicateNumber_ShouldBeRejected()
    {
        var item = await SaveStockItemAsync(onHand: 0);
        await using var context = database.CreateContext();
        var number = await NextOrderNumberAsync(context);
        context.SalesOrders.Add(SalesOrder.Create(number, "Loja A", [(item.ProductId, 1)], User, Now));
        await context.SaveChangesAsync(Ct);

        context.SalesOrders.Add(SalesOrder.Create(number, "Loja B", [(item.ProductId, 1)], User, Now));

        ShouldBeUniqueIndexViolation(await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct)));
    }

    [Fact]
    public async Task SalesOrder_ConcurrentUpdate_ShouldThrowConcurrencyException()
    {
        var item = await SaveStockItemAsync(onHand: 0);
        var orderId = await SaveAwaitingOrderAsync(item);

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstCopy = await first.SalesOrders.SingleAsync(o => o.Id == orderId, Ct);
        var secondCopy = await second.SalesOrders.SingleAsync(o => o.Id == orderId, Ct);

        firstCopy.Cancel([], User, Now);
        await first.SaveChangesAsync(Ct);

        // The second copy still sees AwaitingStock, so the domain allows it; the rowversion must not.
        secondCopy.Cancel([], "outro", Now.AddMinutes(1));
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task SalesOrderItem_WithUnknownProduct_ShouldBeRejected()
    {
        await using var context = database.CreateContext();
        var number = await NextOrderNumberAsync(context);
        context.SalesOrders.Add(SalesOrder.Create(number, "Loja Centro", [(Guid.NewGuid(), 1)], User, Now));

        var exception = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));

        exception.InnerException.ShouldBeOfType<SqlException>().Message.ShouldContain("FK_SalesOrderItems_Products_ProductId");
    }

    [Fact]
    public async Task SaleMovement_ShouldPersistItsType()
    {
        var item = await SaveStockItemAsync(onHand: 0);
        var orderId = await SaveAwaitingOrderAsync(item);

        await using (var context = database.CreateContext())
        {
            var stock = await context.StockItems.SingleAsync(i => i.Id == item.Id, Ct);
            var order = await context.SalesOrders.SingleAsync(o => o.Id == orderId, Ct);
            context.StockMovements.Add(stock.Receive(5, User, Now));
            order.Reserve([stock], User, Now);
            context.StockMovements.AddRange(order.Ship([stock], User, Now.AddMinutes(1)));
            await context.SaveChangesAsync(Ct);
        }

        await using var readContext = database.CreateContext();
        var sale = await readContext.StockMovements.SingleAsync(m => m.StockItemId == item.Id && m.Type == StockMovementType.Sale, Ct);
        var balance = await readContext.StockItems.SingleAsync(i => i.Id == item.Id, Ct);

        sale.Quantity.ShouldBe(-1);
        sale.SourceDocument.ShouldStartWith("SO-");
        balance.OnHand.ShouldBe(4);
        balance.Reserved.ShouldBe(0);
    }

    /// <summary>Same query as the repository; also proves the migration created the sequence.</summary>
    private static async Task<int> NextOrderNumberAsync(StockFlowDbContext context) =>
        (await context.Database.SqlQueryRaw<int>("SELECT NEXT VALUE FOR [SalesOrderNumbers] AS [Value]").ToListAsync(Ct)).Single();

    /// <summary>Saves an order of one unit of the item's product. With no stock, it waits for stock.</summary>
    private async Task<Guid> SaveAwaitingOrderAsync(StockItem item)
    {
        await using var context = database.CreateContext();
        var stock = await context.StockItems.SingleAsync(i => i.Id == item.Id, Ct);
        var order = SalesOrder.Create(await NextOrderNumberAsync(context), "Loja Centro", [(item.ProductId, 1)], User, Now);
        order.Reserve([stock], User, Now);
        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        context.SalesOrders.Add(order);
        await context.SaveChangesAsync(Ct);
        return order.Id;
    }

    [Fact]
    public async Task StockItem_NegativeOnHand_ShouldBeRejectedByDatabase()
    {
        var item = await SaveStockItemAsync(onHand: 1);

        await using var context = database.CreateContext();

        var exception = await Should.ThrowAsync<SqlException>(() =>
            context.StockItems.Where(i => i.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.OnHand, -1), Ct));

        exception.Message.ShouldContain("CK_StockItems_OnHand_NonNegative");
    }

    [Fact]
    public async Task StockMovement_Delete_ShouldBeRejected()
    {
        var item = await SaveStockItemAsync(onHand: 5);

        await using var context = database.CreateContext();
        var movement = await context.StockMovements.FirstAsync(m => m.StockItemId == item.Id, Ct);
        context.StockMovements.Remove(movement);

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Ct));

        await using var readContext = database.CreateContext();
        (await readContext.StockMovements.CountAsync(m => m.StockItemId == item.Id, Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task StockMovement_Update_ShouldBeRejected()
    {
        var item = await SaveStockItemAsync(onHand: 5);

        await using var context = database.CreateContext();
        var movement = await context.StockMovements.FirstAsync(m => m.StockItemId == item.Id, Ct);
        context.Entry(movement).Property(m => m.Quantity).CurrentValue = 500;

        await Should.ThrowAsync<InvalidOperationException>(() => context.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task StockMovement_DeleteWithSynchronousSave_ShouldBeRejected()
    {
        var item = await SaveStockItemAsync(onHand: 5);

        await using var context = database.CreateContext();
        var movement = await context.StockMovements.FirstAsync(m => m.StockItemId == item.Id, Ct);
        context.StockMovements.Remove(movement);

        Should.Throw<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public async Task StockMovement_WithUnknownProduct_ShouldBeRejected()
    {
        var item = await SaveStockItemAsync(onHand: 0);

        await using var context = database.CreateContext();

        // ProductId must exist in Products even though the domain derives it from the stock item.
        var exception = await Should.ThrowAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO StockMovements (Id, StockItemId, ProductId, Type, Quantity, BalanceAfter, OccurredAt, [User])
            VALUES ({Guid.NewGuid()}, {item.Id}, {Guid.NewGuid()}, 1, 1, 1, SYSDATETIMEOFFSET(), 'test')
            """,
            Ct));

        exception.Message.ShouldContain("FK_StockMovements_Products_ProductId");
    }

    [Fact]
    public async Task Movement_OccurredAt_ShouldKeepInstantAndOffset()
    {
        var product = await SaveProductAsync();
        var item = StockItem.Create(product.Id);
        var brasilia = new DateTimeOffset(2026, 12, 1, 7, 30, 0, TimeSpan.FromHours(-3));
        var movement = item.Receive(1, User, brasilia);

        await using (var context = database.CreateContext())
        {
            context.StockItems.Add(item);
            context.StockMovements.Add(movement);
            await context.SaveChangesAsync(Ct);
        }

        await using var readContext = database.CreateContext();
        var loaded = await readContext.StockMovements.SingleAsync(m => m.Id == movement.Id, Ct);

        loaded.OccurredAt.ShouldBe(brasilia);
        loaded.OccurredAt.Offset.ShouldBe(TimeSpan.FromHours(-3));
        loaded.OccurredAt.UtcDateTime.ShouldBe(new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc));
    }
}
