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

    public StockHandlersTests() => currentUser.Setup(u => u.Name).Returns("maria");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private RegisterStockMovementHandler NewRegisterHandler() =>
        new(stock.Object, unitOfWork.Object, currentUser.Object, new FixedTimeProvider(Now));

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

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
