using System.Globalization;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Demo;

/// <summary>
/// Six months of a hardware distributor, lived day by day through the rules of the domain, so the balances always
/// match the movements. It ends the day before the load and gives the same numbers whatever the day.
/// </summary>
internal sealed class DemoScenario
{
    public const int Days = 180;

    private const int LastDay = Days - 1;
    private const string Operator = "operador";
    private const string Buyer = "comprador";

    /// <summary>On the last days the buyer has not looked at the suggestions yet. The calculation after the load makes them.</summary>
    private const int UndecidedDays = 6;

    /// <summary>From this day on, nothing arrives from the suppliers that are late, and the buyer refuses what is discontinued.</summary>
    private const int TroubleDay = 110;

    /// <summary>The first purchase of the new products arrives in the last week.</summary>
    private const int NewProductsDay = Days - 5;

    private const int ShippedOnLastDay = 2;
    private const int ReservedOnLastDay = 4;
    private const int AwaitingOnLastDay = 2;

    private static readonly int[] OrdersPerDay = [3, 5, 4, 4, 3, 5, 4];

    private static readonly int TotalPopularity = DemoCatalog.Products.Sum(product => product.Popularity);

    private readonly DateOnly _firstDay;
    private readonly IReadOnlyList<int> _orderNumbers;
    private readonly List<Shelf> _shelves;
    private readonly List<StockMovement> _movements = [];
    private readonly List<SalesOrder> _orders = [];
    private readonly List<PurchaseSuggestion> _suggestions = [];
    private uint _random = 20_261_204;
    private int _invoice = 1000;

    private DemoScenario(DateOnly today, IReadOnlyList<int> orderNumbers)
    {
        _firstDay = today.AddDays(-Days);
        _orderNumbers = orderNumbers;
        _shelves = [.. DemoCatalog.Products.Select(product => new Shelf(product))];
    }

    /// <summary>How many order numbers the scenario needs.</summary>
    public static int OrderCount { get; } = Enumerable.Range(0, Days).Sum(OrdersOn);

    public IReadOnlyList<Product> Products => [.. _shelves.Select(shelf => shelf.Product)];

    public IReadOnlyList<StockItem> Stock => [.. _shelves.Select(shelf => shelf.Stock)];

    public IReadOnlyList<StockMovement> Movements => _movements;

    public IReadOnlyList<SalesOrder> Orders => _orders;

    public IReadOnlyList<PurchaseSuggestion> Suggestions => _suggestions;

    /// <param name="today">Day of the load, in UTC like the demand.</param>
    /// <param name="orderNumbers"><see cref="OrderCount"/> numbers, in ascending order.</param>
    public static DemoScenario Create(DateOnly today, IReadOnlyList<int> orderNumbers)
    {
        ArgumentNullException.ThrowIfNull(orderNumbers);
        if (orderNumbers.Count != OrderCount)
        {
            throw new ArgumentException($"The scenario needs {OrderCount} order numbers.", nameof(orderNumbers));
        }

        var scenario = new DemoScenario(today, orderNumbers);
        scenario.Run();
        return scenario;
    }

    private static int OrdersOn(int day) =>
        day == LastDay ? ShippedOnLastDay + ReservedOnLastDay + AwaitingOnLastDay : OrdersPerDay[day % OrdersPerDay.Length];

    private void Run()
    {
        for (var day = 0; day < Days; day++)
        {
            if (day == 0)
            {
                FillTheShelves();
            }

            ReceivePurchases(day);
            for (var i = 0; i < OrdersOn(day); i++)
            {
                TakeOrder(day, i);
            }

            CountTheStock(day);
            SuggestPurchases(day);
        }
    }

    // Everything happens from 10:00 to 20:00 UTC, so a day is the same one in Brasília.
    private DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(_firstDay.AddDays(day), new TimeOnly(hour, minute), TimeSpan.Zero);

    private void FillTheShelves()
    {
        foreach (var shelf in _shelves.Where(shelf => shelf.Plan.Story is not (DemoProductStory.New or DemoProductStory.NewWithoutStock)))
        {
            _movements.Add(shelf.Stock.Receive(InitialQuantity(shelf), Operator, At(0, 10), "Saldo inicial"));
        }
    }

    private int InitialQuantity(Shelf shelf)
    {
        if (shelf.Plan.Story is DemoProductStory.Idle)
        {
            return Next(2, 6);
        }

        // Each product starts at a different point of its cycle, so they do not reach the reorder point together.
        var levels = shelf.LevelsOn(_firstDay);
        return levels.ReorderPoint + (levels.EconomicOrderQuantity * Next(10, 100) / 100);
    }

    private void ReceivePurchases(int day)
    {
        foreach (var shelf in _shelves.Where(shelf => shelf.ArrivesOn == day))
        {
            ReceivePurchase(shelf, shelf.Ordered, day);
            shelf.ArrivesOn = null;
            shelf.HasPurchase = false;
        }

        if (day == NewProductsDay)
        {
            foreach (var shelf in _shelves.Where(shelf => shelf.Plan.Story is DemoProductStory.New))
            {
                var levels = shelf.LevelsOn(_firstDay.AddDays(day));
                ReceivePurchase(shelf, levels.ReorderPoint + levels.EconomicOrderQuantity, day);
            }
        }
    }

    private void ReceivePurchase(Shelf shelf, int quantity, int day) =>
        _movements.Add(shelf.Stock.Receive(
            quantity, Operator, At(day, 10), "Compra", string.Create(CultureInfo.InvariantCulture, $"NF-{++_invoice}")));

    private void TakeOrder(int day, int index)
    {
        var awaits = day == LastDay && index >= ShippedOnLastDay + ReservedOnLastDay;
        var lines = awaits ? ChooseMissingProducts(index) : ChooseProducts();
        var shelves = lines.ConvertAll(line => line.Shelf);
        var stock = shelves.ConvertAll(shelf => shelf.Stock);

        var createdAt = At(day, 11).AddMinutes(45 * index);
        var order = SalesOrder.Create(
            _orderNumbers[_orders.Count],
            DemoCatalog.Customers[Next(0, DemoCatalog.Customers.Count)],
            lines.Select(line => (line.Shelf.Product.Id, line.Quantity)),
            Operator,
            createdAt);
        _orders.Add(order);
        order.Reserve(stock, "system", createdAt.AddSeconds(2));

        if (awaits || (day == LastDay && index >= ShippedOnLastDay))
        {
            return;
        }

        var endedAt = createdAt.AddMinutes(40);
        if (_orders.Count % 29 == 0)
        {
            order.Cancel(stock, Operator, endedAt);
            return;
        }

        _movements.AddRange(order.Ship(stock, Operator, endedAt));
        foreach (var (shelf, quantity) in lines)
        {
            shelf.Sales.Add(new DailySales(_firstDay.AddDays(day), quantity));
        }
    }

    private List<(Shelf Shelf, int Quantity)> ChooseProducts()
    {
        var lines = new List<(Shelf Shelf, int Quantity)>();
        var wanted = Next(2, 6);

        // The limit is only for the case of most of the shelves being empty.
        for (var attempt = 0; attempt < 100 && lines.Count < wanted; attempt++)
        {
            var shelf = ChooseByPopularity();
            if (shelf.Stock.Available > 0 && !lines.Exists(line => line.Shelf == shelf))
            {
                var usual = shelf.Plan.UsualQuantity;
                var quantity = Math.Max(1, usual * Next(50, 151) / 100);
                lines.Add((shelf, Math.Min(quantity, shelf.Stock.Available)));
            }
        }

        return lines;
    }

    /// <summary>One product whose supplier is late and another that is there: the order waits for both.</summary>
    private List<(Shelf Shelf, int Quantity)> ChooseMissingProducts(int index)
    {
        var missing = _shelves.Where(shelf => shelf.Plan.Story is DemoProductStory.SupplierIsLate).ElementAt(index % AwaitingOnLastDay);
        var other = _shelves.First(shelf => shelf.Stock.Available > 0 && shelf.Plan.Story is DemoProductStory.Sells);
        return [(missing, missing.Stock.Available + missing.Plan.UsualQuantity), (other, 1)];
    }

    private Shelf ChooseByPopularity()
    {
        var ticket = Next(0, TotalPopularity);
        return _shelves.First(shelf => (ticket -= shelf.Plan.Popularity) < 0);
    }

    /// <summary>Every two weeks someone counts a product, and every month something breaks.</summary>
    private void CountTheStock(int day)
    {
        var shelf = _shelves[Next(0, _shelves.Count)];
        if (shelf.Stock.Available < 10)
        {
            return;
        }

        if (day % 14 == 13)
        {
            var difference = Next(1, 4);
            _movements.Add(shelf.Stock.Adjust(day % 28 == 13 ? -difference : difference, Operator, At(day, 19), "Contagem de inventário"));
        }
        else if (day % 30 == 20)
        {
            _movements.Add(shelf.Stock.Issue(Next(1, 3), Operator, At(day, 19), "Avaria no depósito"));
        }
    }

    private void SuggestPurchases(int day)
    {
        if (day >= Days - UndecidedDays)
        {
            return;
        }

        foreach (var shelf in _shelves.Where(shelf => shelf.Plan.Popularity > 0 && !shelf.HasPurchase))
        {
            var levels = shelf.LevelsOn(_firstDay.AddDays(day));
            if (!levels.CallForPurchase(shelf.Stock.Available))
            {
                continue;
            }

            var suggestion = PurchaseSuggestion.Create(
                shelf.Product.Id, levels.EconomicOrderQuantity, shelf.Stock.Available, levels.ReorderPoint, At(day, 20));
            _suggestions.Add(suggestion);
            shelf.HasPurchase = true;

            var decidedAt = At(day + 1, 12);
            if (day >= TroubleDay && shelf.Plan.Story is DemoProductStory.Discontinued)
            {
                suggestion.Reject(Buyer, decidedAt);
                continue;
            }

            suggestion.Approve(Buyer, decidedAt);
            if (day < TroubleDay || shelf.Plan.Story is not DemoProductStory.SupplierIsLate)
            {
                shelf.Ordered = levels.EconomicOrderQuantity;
                shelf.ArrivesOn = day + 1 + shelf.Product.LeadTimeDays;
            }
        }
    }

    /// <summary>
    /// From <paramref name="min"/> to <paramref name="max"/> − 1. <see cref="Random"/> may change its numbers in a new
    /// version of .NET, and the scripts and tests quote them.
    /// </summary>
    private int Next(int min, int max)
    {
        _random ^= _random << 13;
        _random ^= _random >> 17;
        _random ^= _random << 5;
        return min + (int)(_random % (uint)(max - min));
    }

    /// <summary>A product, its balance and what is known of it during the scenario.</summary>
    private sealed class Shelf
    {
        public Shelf(DemoProduct plan)
        {
            Plan = plan;
            Product = Product.Create(
                Sku.Create(plan.Sku),
                plan.Name,
                plan.UnitCost,
                plan.LeadTimeDays,
                ServiceLevel.FromPercentage(plan.ServiceLevel),
                plan.PackMultiple,
                plan.ManualDemand);
            Stock = StockItem.Create(Product.Id);

            // 4 orders a day with 3.5 products each.
            ExpectedDemand = plan.ManualDemand ?? decimal.Round(14m * plan.Popularity * plan.UsualQuantity / TotalPopularity, 4);
        }

        public DemoProduct Plan { get; }

        public Product Product { get; }

        public StockItem Stock { get; }

        public List<DailySales> Sales { get; } = [];

        public int Ordered { get; set; }

        public int? ArrivesOn { get; set; }

        /// <summary>A purchase is on its way, or the buyer refused it.</summary>
        public bool HasPurchase { get; set; }

        private decimal ExpectedDemand { get; }

        /// <summary>The real calculation. The expected demand counts only on the first 30 days, when there is no history.</summary>
        public ReplenishmentLevels LevelsOn(DateOnly day)
        {
            var past = Sales.FindAll(sale => sale.Date < day);
            var demand = DailyDemand.Estimate(past, past.Count == 0 ? null : past[0].Date, day, ExpectedDemand);
            return ReplenishmentCalculator.Calculate(Product, demand, ReplenishmentParameters.Default);
        }
    }
}
