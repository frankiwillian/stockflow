using StockFlow.Domain.Common;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Domain.Stock;

public class StockItemTests
{
    private const string User = "operador@stockflow";
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 30, 0, TimeSpan.Zero);

    private static StockItem CreateWithBalance(int onHand)
    {
        var item = StockItem.Create(Guid.CreateVersion7());
        if (onHand > 0)
        {
            item.Receive(onHand, User, Now);
        }

        return item;
    }

    [Fact]
    public void Create_ShouldStartWithZeroBalances()
    {
        var productId = Guid.CreateVersion7();

        var item = StockItem.Create(productId);

        item.Id.ShouldNotBe(Guid.Empty);
        item.ProductId.ShouldBe(productId);
        item.OnHand.ShouldBe(0);
        item.Reserved.ShouldBe(0);
        item.Available.ShouldBe(0);
    }

    [Fact]
    public void Create_WithEmptyProductId_ShouldThrow()
    {
        var exception = Should.Throw<DomainException>(() => StockItem.Create(Guid.Empty));

        exception.Code.ShouldBe("stock.invalid_product");
    }

    [Fact]
    public void Available_ShouldBeOnHandMinusReserved()
    {
        var item = CreateWithBalance(10);

        item.Reserve(4);

        item.Available.ShouldBe(item.OnHand - item.Reserved);
        item.Available.ShouldBe(6);
    }

    [Fact]
    public void Reserve_ShouldIncreaseReservedAndKeepOnHand()
    {
        var item = CreateWithBalance(10);

        item.Reserve(3);
        item.Reserve(2);

        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(5);
        item.Available.ShouldBe(5);
    }

    [Fact]
    public void Reserve_WholeAvailable_ShouldLeaveZeroAvailable()
    {
        var item = CreateWithBalance(10);

        item.Reserve(10);

        item.Reserved.ShouldBe(10);
        item.Available.ShouldBe(0);
    }

    [Fact]
    public void Reserve_MoreThanAvailable_ShouldThrowAndKeepBalances()
    {
        var item = CreateWithBalance(10);
        item.Reserve(6);

        var exception = Should.Throw<DomainException>(() => item.Reserve(5));

        exception.Code.ShouldBe("stock.insufficient_stock");
        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Reserve_WithNonPositiveQuantity_ShouldThrow(int quantity)
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Reserve(quantity));

        exception.Code.ShouldBe("stock.invalid_quantity");
        item.Reserved.ShouldBe(0);
    }

    [Fact]
    public void Release_ShouldDecreaseReserved()
    {
        var item = CreateWithBalance(10);
        item.Reserve(6);

        item.Release(4);

        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(2);
        item.Available.ShouldBe(8);
    }

    [Fact]
    public void Release_MoreThanReserved_ShouldThrowAndKeepBalances()
    {
        var item = CreateWithBalance(10);
        item.Reserve(3);

        var exception = Should.Throw<DomainException>(() => item.Release(4));

        exception.Code.ShouldBe("stock.insufficient_reserved");
        item.Reserved.ShouldBe(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Release_WithNonPositiveQuantity_ShouldThrow(int quantity)
    {
        var item = CreateWithBalance(10);
        item.Reserve(3);

        var exception = Should.Throw<DomainException>(() => item.Release(quantity));

        exception.Code.ShouldBe("stock.invalid_quantity");
        item.Reserved.ShouldBe(3);
    }

    [Fact]
    public void ShipReserved_ShouldDecreaseOnHandAndReservedAndReturnSaleMovement()
    {
        var item = CreateWithBalance(10);
        item.Reserve(4);

        var movement = item.ShipReserved(4, User, Now, "SO-000001");

        item.OnHand.ShouldBe(6);
        item.Reserved.ShouldBe(0);
        item.Available.ShouldBe(6);
        movement.Type.ShouldBe(StockMovementType.Sale);
        movement.Quantity.ShouldBe(-4);
        movement.BalanceAfter.ShouldBe(6);
        movement.SourceDocument.ShouldBe("SO-000001");
        movement.User.ShouldBe(User);
        movement.OccurredAt.ShouldBe(Now);
    }

    [Fact]
    public void ShipReserved_ShouldKeepOtherReservations()
    {
        var item = CreateWithBalance(10);
        item.Reserve(4);
        item.Reserve(3);

        item.ShipReserved(4, User, Now, "SO-000001");

        item.OnHand.ShouldBe(6);
        item.Reserved.ShouldBe(3);
        item.Available.ShouldBe(3);
    }

    [Fact]
    public void ShipReserved_MoreThanReserved_ShouldThrowAndKeepBalances()
    {
        var item = CreateWithBalance(10);
        item.Reserve(3);

        var exception = Should.Throw<DomainException>(() => item.ShipReserved(4, User, Now, "SO-000001"));

        exception.Code.ShouldBe("stock.insufficient_reserved");
        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ShipReserved_WithNonPositiveQuantity_ShouldThrow(int quantity)
    {
        var item = CreateWithBalance(10);
        item.Reserve(3);

        var exception = Should.Throw<DomainException>(() => item.ShipReserved(quantity, User, Now, "SO-000001"));

        exception.Code.ShouldBe("stock.invalid_quantity");
        item.Reserved.ShouldBe(3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ShipReserved_WithoutSourceDocument_ShouldThrowAndKeepBalances(string? sourceDocument)
    {
        var item = CreateWithBalance(10);
        item.Reserve(3);

        var exception = Should.Throw<DomainException>(() => item.ShipReserved(3, User, Now, sourceDocument!));

        exception.Code.ShouldBe("stock.source_document_required");
        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(3);
    }

    [Fact]
    public void ShipReserved_RejectedByMovementValidation_ShouldKeepBalances()
    {
        var item = CreateWithBalance(10);
        item.Reserve(3);

        var exception = Should.Throw<DomainException>(() => item.ShipReserved(3, " ", Now, "SO-000001"));

        exception.Code.ShouldBe("stock.invalid_user");
        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(3);
    }

    [Fact]
    public void Receive_ShouldIncreaseOnHandAndReturnInboundMovement()
    {
        var item = CreateWithBalance(5);

        var movement = item.Receive(20, User, Now, sourceDocument: "NF-1001");

        item.OnHand.ShouldBe(25);
        movement.Type.ShouldBe(StockMovementType.Inbound);
        movement.Quantity.ShouldBe(20);
        movement.StockItemId.ShouldBe(item.Id);
        movement.ProductId.ShouldBe(item.ProductId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Receive_WithNonPositiveQuantity_ShouldThrow(int quantity)
    {
        var item = CreateWithBalance(5);

        var exception = Should.Throw<DomainException>(() => item.Receive(quantity, User, Now));

        exception.Code.ShouldBe("stock.invalid_quantity");
        item.OnHand.ShouldBe(5);
    }

    [Fact]
    public void Issue_ShouldDecreaseOnHandAndReturnOutboundMovement()
    {
        var item = CreateWithBalance(10);

        var movement = item.Issue(4, User, Now);

        item.OnHand.ShouldBe(6);
        movement.Type.ShouldBe(StockMovementType.Outbound);
        movement.Quantity.ShouldBe(-4);
    }

    [Fact]
    public void Issue_WholeBalance_ShouldLeaveZero()
    {
        var item = CreateWithBalance(10);

        item.Issue(10, User, Now);

        item.OnHand.ShouldBe(0);
        item.Available.ShouldBe(0);
    }

    [Fact]
    public void Issue_MoreThanOnHand_ShouldThrowAndKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Issue(11, User, Now));

        exception.Code.ShouldBe("stock.insufficient_stock");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Issue_WithZeroBalance_ShouldThrow()
    {
        var item = CreateWithBalance(0);

        var exception = Should.Throw<DomainException>(() => item.Issue(1, User, Now));

        exception.Code.ShouldBe("stock.insufficient_stock");
    }

    [Fact]
    public void Issue_AboveAvailable_WithReservations_ShouldThrowAndKeepBalances()
    {
        var item = CreateWithBalance(10);
        item.Reserve(7);

        var exception = Should.Throw<DomainException>(() => item.Issue(4, User, Now));

        exception.Code.ShouldBe("stock.insufficient_stock");
        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(7);
    }

    [Fact]
    public void Issue_UpToAvailable_WithReservations_ShouldSucceed()
    {
        var item = CreateWithBalance(10);
        item.Reserve(7);

        item.Issue(3, User, Now);

        item.OnHand.ShouldBe(7);
        item.Reserved.ShouldBe(7);
        item.Available.ShouldBe(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Issue_WithNonPositiveQuantity_ShouldThrow(int quantity)
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Issue(quantity, User, Now));

        exception.Code.ShouldBe("stock.invalid_quantity");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Adjust_Positive_ShouldIncreaseOnHand()
    {
        var item = CreateWithBalance(10);

        var movement = item.Adjust(3, User, Now, "Sobra no inventário");

        item.OnHand.ShouldBe(13);
        movement.Type.ShouldBe(StockMovementType.Adjustment);
        movement.Quantity.ShouldBe(3);
    }

    [Fact]
    public void Adjust_Negative_ShouldDecreaseOnHand()
    {
        var item = CreateWithBalance(10);

        var movement = item.Adjust(-3, User, Now, "Avaria");

        item.OnHand.ShouldBe(7);
        movement.Quantity.ShouldBe(-3);
    }

    [Fact]
    public void Adjust_NegativeToZero_ShouldLeaveZero()
    {
        var item = CreateWithBalance(10);

        item.Adjust(-10, User, Now, "Perda total");

        item.OnHand.ShouldBe(0);
    }

    [Fact]
    public void Adjust_NegativeBelowZero_ShouldThrowAndKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Adjust(-11, User, Now, "Avaria"));

        exception.Code.ShouldBe("stock.insufficient_stock");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Adjust_NegativeBelowReserved_ShouldThrowAndKeepBalances()
    {
        var item = CreateWithBalance(10);
        item.Reserve(7);

        var exception = Should.Throw<DomainException>(() => item.Adjust(-4, User, Now, "Avaria"));

        exception.Code.ShouldBe("stock.insufficient_stock");
        item.OnHand.ShouldBe(10);
        item.Reserved.ShouldBe(7);
    }

    [Fact]
    public void Adjust_WithIntMinValue_ShouldThrowInsufficientStock()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Adjust(int.MinValue, User, Now, "Avaria"));

        exception.Code.ShouldBe("stock.insufficient_stock");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Adjust_WithZeroDelta_ShouldThrow()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Adjust(0, User, Now, "Conferência"));

        exception.Code.ShouldBe("stock.invalid_quantity");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Adjust_WithoutReason_ShouldThrow(string? reason)
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Adjust(-1, User, Now, reason!));

        exception.Code.ShouldBe("stock.reason_required");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Movement_ShouldRecordUserDateReasonAndSourceDocument()
    {
        var item = CreateWithBalance(10);

        var movement = item.Adjust(-2, "  " + User + "  ", Now, "  Avaria no transporte  ", "  INV-2026-12  ");

        movement.Id.ShouldNotBe(Guid.Empty);
        movement.User.ShouldBe(User);
        movement.OccurredAt.ShouldBe(Now);
        movement.Reason.ShouldBe("Avaria no transporte");
        movement.SourceDocument.ShouldBe("INV-2026-12");
    }

    [Fact]
    public void Movement_WithoutOptionalValues_ShouldLeaveThemNull()
    {
        var item = CreateWithBalance(0);

        var movement = item.Receive(1, User, Now, reason: "  ", sourceDocument: "");

        movement.Reason.ShouldBeNull();
        movement.SourceDocument.ShouldBeNull();
    }

    [Fact]
    public void Movement_ShouldRecordBalanceAfter()
    {
        var item = CreateWithBalance(0);

        item.Receive(10, User, Now).BalanceAfter.ShouldBe(10);
        item.Issue(4, User, Now).BalanceAfter.ShouldBe(6);
        item.Adjust(-1, User, Now, "Avaria").BalanceAfter.ShouldBe(5);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Movement_WithoutUser_ShouldThrow(string? user)
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Issue(1, user!, Now));

        exception.Code.ShouldBe("stock.invalid_user");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Movement_WithTooLongUser_ShouldThrow()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() =>
            item.Issue(1, new string('u', StockMovement.UserMaxLength + 1), Now));

        exception.Code.ShouldBe("stock.invalid_user");
    }

    [Fact]
    public void Movement_WithTooLongReason_ShouldThrowAndKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() =>
            item.Adjust(-1, User, Now, new string('r', StockMovement.ReasonMaxLength + 1)));

        exception.Code.ShouldBe("stock.invalid_reason");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Movement_WithTooLongSourceDocument_ShouldThrowAndKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() =>
            item.Receive(1, User, Now, sourceDocument: new string('d', StockMovement.SourceDocumentMaxLength + 1)));

        exception.Code.ShouldBe("stock.invalid_source_document");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Issue_RejectedByMovementValidation_ShouldKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() =>
            item.Issue(3, User, Now, sourceDocument: new string('d', StockMovement.SourceDocumentMaxLength + 1)));

        exception.Code.ShouldBe("stock.invalid_source_document");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Movement_AtMaxLengths_ShouldSucceed()
    {
        var item = CreateWithBalance(10);

        var movement = item.Adjust(
            -1,
            new string('u', StockMovement.UserMaxLength),
            Now,
            new string('r', StockMovement.ReasonMaxLength),
            new string('d', StockMovement.SourceDocumentMaxLength));

        movement.User.Length.ShouldBe(StockMovement.UserMaxLength);
        movement.Reason!.Length.ShouldBe(StockMovement.ReasonMaxLength);
        movement.SourceDocument!.Length.ShouldBe(StockMovement.SourceDocumentMaxLength);
    }

    [Fact]
    public void Movement_WithDefaultDate_ShouldThrowAndKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Issue(1, User, default));

        exception.Code.ShouldBe("stock.invalid_occurred_at");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Receive_AboveIntRange_ShouldThrowAndKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Receive(int.MaxValue, User, Now));

        exception.Code.ShouldBe("stock.balance_overflow");
        item.OnHand.ShouldBe(10);
    }

    [Fact]
    public void Adjust_AboveIntRange_ShouldThrowAndKeepBalance()
    {
        var item = CreateWithBalance(10);

        var exception = Should.Throw<DomainException>(() => item.Adjust(int.MaxValue, User, Now, "Recontagem"));

        exception.Code.ShouldBe("stock.balance_overflow");
        item.OnHand.ShouldBe(10);
    }
}
