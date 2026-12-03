using StockFlow.Domain.Purchasing;

namespace StockFlow.UnitTests.Domain.Purchasing;

public class PurchaseHistoryTests
{
    private static readonly DateTimeOffset Decided = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NeverSuggested_ShouldAllowASuggestion() => PurchaseHistory.None.AllowsSuggestion.ShouldBeTrue();

    [Fact]
    public void NeverSuggestedWithArrivals_ShouldAllowASuggestion() =>
        new PurchaseHistory(HasOpen: false, LastDecidedAt: null, LastArrivalAt: Decided).AllowsSuggestion.ShouldBeTrue();

    [Fact]
    public void OpenSuggestion_ShouldNotAllowAnother()
    {
        new PurchaseHistory(HasOpen: true, LastDecidedAt: null, LastArrivalAt: null).AllowsSuggestion.ShouldBeFalse();
        new PurchaseHistory(HasOpen: true, LastDecidedAt: Decided, LastArrivalAt: Decided.AddDays(1)).AllowsSuggestion.ShouldBeFalse();
    }

    [Fact]
    public void Decision_ShouldHoldUntilGoodsArrive()
    {
        new PurchaseHistory(HasOpen: false, Decided, LastArrivalAt: null).AllowsSuggestion.ShouldBeFalse();
        new PurchaseHistory(HasOpen: false, Decided, Decided.AddSeconds(-1)).AllowsSuggestion.ShouldBeFalse();
        new PurchaseHistory(HasOpen: false, Decided, Decided).AllowsSuggestion.ShouldBeFalse();
        new PurchaseHistory(HasOpen: false, Decided, Decided.AddSeconds(1)).AllowsSuggestion.ShouldBeTrue();
    }

    [Fact]
    public void Decision_ShouldCompareInstantsAndNotLocalTimes() =>
        // 08:00 in Brasília is 11:00 UTC, an hour after the decision.
        new PurchaseHistory(HasOpen: false, Decided, new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.FromHours(-3)))
            .AllowsSuggestion.ShouldBeTrue();
}
