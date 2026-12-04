using StockFlow.Application.Demo;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;

namespace StockFlow.UnitTests.Application.Demo;

public class DemoScenarioTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);
    private static readonly DemoScenario Scenario = Create(Today);

    private static DemoScenario Create(DateOnly today) => DemoScenario.Create(today, [.. Enumerable.Range(1, DemoScenario.OrderCount)]);

    /// <summary>Everything people see, with days before the load instead of dates and SKUs instead of ids.</summary>
    private static List<string> Describe(DemoScenario scenario, DateOnly today)
    {
        var skus = scenario.Products.ToDictionary(p => p.Id, p => p.Sku.Value);
        string When(DateTimeOffset? at) => at is { } value ? (value - new DateTimeOffset(today, default, TimeSpan.Zero)).ToString() : "-";

        return
        [
            .. scenario.Products.Select(p => $"{p.Sku} {p.Name} {p.UnitCost} {p.LeadTimeDays} {p.ManualDailyDemand}"),
            .. scenario.Stock.Select(s => $"{skus[s.ProductId]} {s.OnHand} {s.Reserved}"),
            .. scenario.Movements.Select(m => $"{m.Type} {m.Quantity} {m.BalanceAfter} {m.User} {m.Reason} {m.SourceDocument} {When(m.OccurredAt)}"),
            .. scenario.Orders.Select(o =>
                $"{o.Number} {o.CustomerName} {o.Status} {When(o.CreatedAt)} {string.Join(',', o.Items.Select(i => $"{skus[i.ProductId]}x{i.Quantity}"))}"),
            .. scenario.Suggestions.Select(s => $"{skus[s.ProductId]} {s.Quantity} {s.Status} {When(s.CreatedAt)} {When(s.DecidedAt)}"),
        ];
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)] // another weekday and another month
    public void Create_ShouldGiveTheSameNumbersOnAnyDay(int daysLater)
    {
        var other = Today.AddDays(daysLater);

        Describe(Create(other), other).ShouldBe(Describe(Scenario, Today));
    }

    [Fact]
    public void Create_ShouldCoverSixMonthsThatEndYesterday()
    {
        DateTimeOffset[] dates =
        [
            .. Scenario.Movements.Select(m => m.OccurredAt),
            .. Scenario.Orders.SelectMany(o => new[] { o.CreatedAt, o.StatusChangedAt }),
            .. Scenario.Suggestions.SelectMany(s => new[] { s.CreatedAt, s.DecidedAt!.Value }),
        ];
        var sales = Scenario.Movements.Where(m => m.Type is StockMovementType.Sale)
            .Select(m => DateOnly.FromDateTime(m.OccurredAt.UtcDateTime)).Distinct().ToList();

        dates.Max().ShouldBeLessThan(new DateTimeOffset(Today, default, TimeSpan.Zero));
        sales.Min().ShouldBe(Today.AddDays(-DemoScenario.Days));
        sales.Max().ShouldBe(Today.AddDays(-1));
        sales.Count.ShouldBe(DemoScenario.Days);
    }

    // Brasília is three hours behind, so a sale before 3:00 UTC would be on another day there.
    [Fact]
    public void Create_ShouldHappenInTheSameDayInBrasiliaAndInUtc()
    {
        Scenario.Movements.ShouldAllBe(m => m.OccurredAt.UtcDateTime.Hour >= 3);
        Scenario.Orders.ShouldAllBe(o => o.CreatedAt.UtcDateTime.Hour >= 3);
    }

    [Fact]
    public void Create_ShouldKeepTheBalancesEqualToTheMovementsAndTheReservations()
    {
        var movements = Scenario.Movements.ToLookup(m => m.StockItemId);
        var reserved = Scenario.Orders.Where(o => o.Status is SalesOrderStatus.Reserved)
            .SelectMany(o => o.Items).ToLookup(i => i.ProductId);

        Scenario.Products.Count.ShouldBe(50);
        Scenario.Stock.Select(s => s.ProductId).ShouldBe(Scenario.Products.Select(p => p.Id));
        foreach (var item in Scenario.Stock)
        {
            var history = movements[item.Id].ToList();
            item.OnHand.ShouldBe(history.Sum(m => m.Quantity));
            item.Reserved.ShouldBe(reserved[item.ProductId].Sum(i => i.Quantity));
            history.Select(m => m.OccurredAt).ShouldBe(history.Select(m => m.OccurredAt).Order());
        }
    }

    [Fact]
    public void Create_ShouldNumberTheOrdersInTheOrderTheyWereMade()
    {
        Scenario.Orders.Select(o => o.Number).ShouldBe(Enumerable.Range(1, DemoScenario.OrderCount));
        Scenario.Orders.Select(o => o.CreatedAt).ShouldBe(Scenario.Orders.Select(o => o.CreatedAt).Order());
    }

    [Fact]
    public void Create_ShouldHaveEveryKindOfOrderMovementAndDecision()
    {
        // An order is Created for seconds, until the Worker reserves it.
        Scenario.Orders.Select(o => o.Status).Distinct().ShouldBe(
            Enum.GetValues<SalesOrderStatus>().Except([SalesOrderStatus.Created]), ignoreOrder: true);
        Scenario.Movements.Select(m => m.Type).Distinct().ShouldBe(Enum.GetValues<StockMovementType>(), ignoreOrder: true);

        // The open suggestions come from the nightly calculation, which runs after the load.
        Scenario.Suggestions.Select(s => s.Status).Distinct().ShouldBe(
            [PurchaseSuggestionStatus.Approved, PurchaseSuggestionStatus.Rejected], ignoreOrder: true);
    }

    [Fact]
    public void Create_ShouldSuggestAPurchaseOnlyAtTheReorderPointAndWithNoOtherOnItsWay()
    {
        Scenario.Suggestions.ShouldAllBe(s => s.Available <= s.ReorderPoint && s.DecidedAt > s.CreatedAt);
        foreach (var suggestions in Scenario.Suggestions.GroupBy(s => s.ProductId))
        {
            var arrivals = Scenario.Movements
                .Where(m => m.ProductId == suggestions.Key && m.Type is StockMovementType.Inbound).Select(m => m.OccurredAt).ToList();
            foreach (var (previous, next) in suggestions.Zip(suggestions.Skip(1)))
            {
                arrivals.ShouldContain(at => at > previous.DecidedAt && at < next.CreatedAt);
            }
        }
    }

    [Fact]
    public void Create_ShouldReceiveTheNewProductsInTheLastWeek()
    {
        var newProducts = Scenario.Products.Where(p => p.ManualDailyDemand is not null).Select(p => p.Id).ToList();
        var movements = Scenario.Movements.Where(m => newProducts.Contains(m.ProductId)).ToList();

        newProducts.Count.ShouldBe(3);
        movements.Select(m => m.ProductId).Distinct().Count().ShouldBe(2);
        movements.ShouldAllBe(m => m.OccurredAt >= new DateTimeOffset(Today.AddDays(-7), default, TimeSpan.Zero));
    }

    // The README tells people to do this.
    [Fact]
    public void NewestOrderThatWaits_ShouldReserveWhenTheLatePurchaseArrives()
    {
        var scenario = Create(Today);
        var order = scenario.Orders[^1];
        order.Status.ShouldBe(SalesOrderStatus.AwaitingStock);
        var late = scenario.Products.Single(p => p.Sku.Value == "MAN-007");
        var item = scenario.Stock.Single(s => s.ProductId == late.Id);
        order.Items.ShouldContain(i => i.ProductId == late.Id);
        item.Available.ShouldBe(0);

        item.Receive(100, "gestor", DateTimeOffset.UnixEpoch);
        order.Reserve(scenario.Stock, "system", DateTimeOffset.UnixEpoch);

        order.Status.ShouldBe(SalesOrderStatus.Reserved);
    }

    [Fact]
    public void Create_WithTheWrongQuantityOfNumbers_ShouldFail() =>
        Should.Throw<ArgumentException>(() => DemoScenario.Create(Today, [1, 2]));
}
