using StockFlow.Domain.Common;
using StockFlow.Domain.Purchasing;

namespace StockFlow.UnitTests.Domain.Purchasing;

public class PurchaseSuggestionTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Created.AddHours(1);

    private static PurchaseSuggestion NewSuggestion() =>
        PurchaseSuggestion.Create(Guid.CreateVersion7(), quantity: 276, available: 110, reorderPoint: 110, Created);

    private static void Decide(PurchaseSuggestion suggestion, PurchaseSuggestionStatus decision, string user, DateTimeOffset at)
    {
        if (decision is PurchaseSuggestionStatus.Approved)
        {
            suggestion.Approve(user, at);
        }
        else
        {
            suggestion.Reject(user, at);
        }
    }

    [Fact]
    public void Create_ShouldStartOpenWithTheNumbersBehindIt()
    {
        var productId = Guid.CreateVersion7();

        var suggestion = PurchaseSuggestion.Create(productId, 276, 110, 110, Created);

        suggestion.Id.ShouldNotBe(Guid.Empty);
        suggestion.ProductId.ShouldBe(productId);
        (suggestion.Quantity, suggestion.Available, suggestion.ReorderPoint).ShouldBe((276, 110, 110));
        suggestion.Status.ShouldBe(PurchaseSuggestionStatus.Open);
        suggestion.CreatedAt.ShouldBe(Created);
        suggestion.DecidedAt.ShouldBeNull();
        suggestion.DecidedBy.ShouldBeNull();
    }

    [Fact]
    public void Create_WithoutProduct_ShouldThrow() =>
        Should.Throw<DomainException>(() => PurchaseSuggestion.Create(Guid.Empty, 276, 110, 110, Created))
            .Code.ShouldBe("purchase_suggestion.invalid_product");

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNothingToBuy_ShouldThrow(int quantity) =>
        Should.Throw<DomainException>(() => PurchaseSuggestion.Create(Guid.CreateVersion7(), quantity, 110, 110, Created))
            .Code.ShouldBe("purchase_suggestion.invalid_quantity");

    [Theory]
    [InlineData(PurchaseSuggestionStatus.Approved)]
    [InlineData(PurchaseSuggestionStatus.Rejected)]
    public void Decide_ShouldRecordWhoAndWhen(PurchaseSuggestionStatus decision)
    {
        var suggestion = NewSuggestion();

        Decide(suggestion, decision, " comprador ", Later);

        suggestion.Status.ShouldBe(decision);
        suggestion.DecidedBy.ShouldBe("comprador");
        suggestion.DecidedAt.ShouldBe(Later);
    }

    [Theory]
    [InlineData(PurchaseSuggestionStatus.Approved)]
    [InlineData(PurchaseSuggestionStatus.Rejected)]
    public void Decide_TheSameAgain_ShouldKeepTheFirstDecision(PurchaseSuggestionStatus decision)
    {
        var suggestion = NewSuggestion();
        Decide(suggestion, decision, "comprador", Later);

        Decide(suggestion, decision, "outro", Later.AddHours(1));

        suggestion.DecidedBy.ShouldBe("comprador");
        suggestion.DecidedAt.ShouldBe(Later);
    }

    [Theory]
    [InlineData(PurchaseSuggestionStatus.Approved, PurchaseSuggestionStatus.Rejected)]
    [InlineData(PurchaseSuggestionStatus.Rejected, PurchaseSuggestionStatus.Approved)]
    public void Decide_TheOpposite_ShouldThrowAndChangeNothing(PurchaseSuggestionStatus first, PurchaseSuggestionStatus second)
    {
        var suggestion = NewSuggestion();
        Decide(suggestion, first, "comprador", Later);

        Should.Throw<DomainException>(() => Decide(suggestion, second, "outro", Later.AddHours(1)))
            .Code.ShouldBe("purchase_suggestion.already_decided");

        suggestion.Status.ShouldBe(first);
        suggestion.DecidedBy.ShouldBe("comprador");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Decide_WithoutUser_ShouldThrowAndStayOpen(string? user)
    {
        var suggestion = NewSuggestion();

        Should.Throw<DomainException>(() => suggestion.Approve(user!, Later)).Code.ShouldBe("purchase_suggestion.invalid_user");

        suggestion.Status.ShouldBe(PurchaseSuggestionStatus.Open);
    }
}
