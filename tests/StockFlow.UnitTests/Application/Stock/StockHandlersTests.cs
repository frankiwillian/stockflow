using Moq;
using StockFlow.Application.Common;
using StockFlow.Application.Stock;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application.Stock;

public class StockHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 30, 0, TimeSpan.Zero);

    private readonly Mock<IStockRepository> stock = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly Mock<ICurrentUser> currentUser = new();
    private readonly RecordingOutbox outbox = new();

    public StockHandlersTests() => currentUser.Setup(u => u.Name).Returns("maria");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private RegisterStockMovementHandler NewRegisterHandler() =>
        new(stock.Object, unitOfWork.Object, outbox, currentUser.Object, new FixedTimeProvider(Now));

    [Theory]
    [InlineData(StockMovementType.Inbound, 5, true)]
    [InlineData(StockMovementType.Adjustment, 5, true)]
    [InlineData(StockMovementType.Adjustment, -5, false)]
    [InlineData(StockMovementType.Outbound, 5, false)]
    public async Task RegisterStockMovement_ShouldAnnounceStockOnlyWhenItIncreases(StockMovementType type, int quantity, bool announced)
    {
        var item = StockItem.Create(Guid.NewGuid());
        item.Receive(10, "joao", Now);
        stock.Setup(s => s.GetByProductIdAsync(item.ProductId, It.IsAny<CancellationToken>())).ReturnsAsync(item);

        await NewRegisterHandler().HandleAsync(new RegisterStockMovementCommand(item.ProductId, type, quantity, "Contagem", null), Ct);

        outbox.Events.OfType<StockBecameAvailable>().SelectMany(e => e.ProductIds)
            .ShouldBe(announced ? [item.ProductId] : []);
    }

    [Theory]
    [InlineData(StockMovementType.Inbound, 5, 15)]
    [InlineData(StockMovementType.Outbound, 5, 5)]
    [InlineData(StockMovementType.Adjustment, -5, 5)]
    [InlineData(StockMovementType.Adjustment, 5, null)] // a count found more: nothing arrived and nothing left
    public async Task RegisterStockMovement_ShouldPublishTheLevelWhenStockLeavesOrArrives(StockMovementType type, int quantity, int? after)
    {
        var item = StockItem.Create(Guid.NewGuid());
        item.Receive(10, "joao", Now);
        stock.Setup(s => s.GetByProductIdAsync(item.ProductId, It.IsAny<CancellationToken>())).ReturnsAsync(item);

        await NewRegisterHandler().HandleAsync(new RegisterStockMovementCommand(item.ProductId, type, quantity, "Contagem", null), Ct);

        outbox.Events.OfType<StockLevelChanged>().SelectMany(e => e.Changes)
            .ShouldBe(after is null ? [] : [new StockLevelChange(item.ProductId, 10, after.Value)]);
    }

    [Fact]
    public async Task RegisterStockMovement_WithUnknownProduct_ShouldThrowNotFound()
    {
        var command = new RegisterStockMovementCommand(Guid.NewGuid(), StockMovementType.Inbound, 10, null, null);

        var exception = await Should.ThrowAsync<NotFoundException>(() => NewRegisterHandler().HandleAsync(command, Ct));

        exception.Code.ShouldBe("product.not_found");
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterStockMovement_Inbound_ShouldAddMovementWithUserAndTimeAndSave()
    {
        var item = StockItem.Create(Guid.NewGuid());
        stock.Setup(s => s.GetByProductIdAsync(item.ProductId, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        var command = new RegisterStockMovementCommand(item.ProductId, StockMovementType.Inbound, 10, "Recebimento", "NF-1");

        var response = await NewRegisterHandler().HandleAsync(command, Ct);

        response.Movement.User.ShouldBe("maria");
        response.Movement.OccurredAt.ShouldBe(Now);
        response.Movement.Quantity.ShouldBe(10);
        response.Balance.OnHand.ShouldBe(10);
        stock.Verify(s => s.AddMovement(It.IsAny<StockMovement>()), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetStockHistory_WithUnknownProduct_ShouldThrowNotFound()
    {
        var handler = new GetStockHistoryHandler(stock.Object);

        var exception = await Should.ThrowAsync<NotFoundException>(() =>
            handler.HandleAsync(new GetStockHistoryQuery(Guid.NewGuid(), Page: 1, PageSize: 20), Ct));

        exception.Code.ShouldBe("product.not_found");
    }
}
