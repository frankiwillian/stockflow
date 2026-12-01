using StockFlow.Domain.Common;

namespace StockFlow.Domain.Products;

/// <summary>
/// A product and the parameters used to decide when and how much to buy (docs/produto/visao.md).
/// Every change goes through the same validation, so an invalid product never exists.
/// The SKU never changes after creation.
/// </summary>
public sealed class Product
{
    public const int NameMaxLength = 200;

    /// <summary>Decimal places kept for money and demand values; more would be silently rounded by storage.</summary>
    public const int MaxDecimalPlaces = 4;

    /// <summary>Largest money or demand value that fits in storage (18 digits, 4 of them decimal).</summary>
    public const decimal MaxDecimalValue = 99_999_999_999_999.9999m;

    private Product(Guid id, Sku sku)
    {
        Id = id;
        Sku = sku;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private Product() => Sku = null!;

    public Guid Id { get; }

    public Sku Sku { get; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Unit cost in the system currency. Also the base of the holding cost in the EOQ.</summary>
    public decimal UnitCost { get; private set; }

    /// <summary>Days between ordering from the supplier and receiving the goods.</summary>
    public int LeadTimeDays { get; private set; }

    public ServiceLevel ServiceLevel { get; private set; } = ServiceLevel.Default;

    /// <summary>Purchase quantities are rounded up to a multiple of this value.</summary>
    public int PackMultiple { get; private set; }

    /// <summary>Daily demand used while the product has less than 30 days of sales history.</summary>
    public decimal? ManualDailyDemand { get; private set; }

    public static Product Create(
        Sku sku,
        string name,
        decimal unitCost,
        int leadTimeDays,
        ServiceLevel? serviceLevel = null,
        int packMultiple = 1,
        decimal? manualDailyDemand = null)
    {
        ArgumentNullException.ThrowIfNull(sku);

        var product = new Product(Guid.CreateVersion7(), sku);
        product.Update(name, unitCost, leadTimeDays, serviceLevel ?? ServiceLevel.Default, packMultiple, manualDailyDemand);
        return product;
    }

    public void Update(
        string name,
        decimal unitCost,
        int leadTimeDays,
        ServiceLevel serviceLevel,
        int packMultiple,
        decimal? manualDailyDemand)
    {
        ArgumentNullException.ThrowIfNull(serviceLevel);

        // Validate everything before changing any state, so a failed update leaves the product as it was.
        var normalizedName = NormalizeName(name);

        if (unitCost <= 0 || !FitsStorage(unitCost))
        {
            throw new DomainException(
                "product.invalid_unit_cost",
                $"Unit cost must be greater than zero, at most {MaxDecimalValue} and have at most {MaxDecimalPlaces} decimal places.");
        }

        if (leadTimeDays < 1)
        {
            throw new DomainException("product.invalid_lead_time", "Lead time must be at least 1 day.");
        }

        if (packMultiple < 1)
        {
            throw new DomainException("product.invalid_pack_multiple", "Pack multiple must be at least 1.");
        }

        if (manualDailyDemand is { } demand && (demand < 0 || !FitsStorage(demand)))
        {
            throw new DomainException(
                "product.invalid_manual_demand",
                $"Manual daily demand cannot be negative, must be at most {MaxDecimalValue} and have at most {MaxDecimalPlaces} decimal places.");
        }

        Name = normalizedName;
        UnitCost = unitCost;
        LeadTimeDays = leadTimeDays;
        ServiceLevel = serviceLevel;
        PackMultiple = packMultiple;
        ManualDailyDemand = manualDailyDemand;
    }

    private static bool FitsStorage(decimal value) =>
        value <= MaxDecimalValue && decimal.Round(value, MaxDecimalPlaces) == value;

    private static string NormalizeName(string? name)
    {
        var normalized = name?.Trim() ?? string.Empty;

        if (normalized.Length is 0 or > NameMaxLength)
        {
            throw new DomainException(
                "product.invalid_name",
                $"Name is required and must have at most {NameMaxLength} characters.");
        }

        return normalized;
    }
}
