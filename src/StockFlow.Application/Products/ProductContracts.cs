using StockFlow.Domain.Products;

namespace StockFlow.Application.Products;

public sealed record CreateProductRequest
{
    /// <summary>Stock keeping unit: 3 to 20 characters, A-Z, digits and single hyphens. Stored in upper case and unique.</summary>
    /// <example>PAR-M8-50</example>
    public required string Sku { get; init; }

    /// <summary>Product name, up to 200 characters.</summary>
    /// <example>Parafuso sextavado M8 x 50 mm</example>
    public required string Name { get; init; }

    /// <summary>Unit cost, greater than zero, with up to 4 decimal places.</summary>
    /// <example>1.25</example>
    public decimal UnitCost { get; init; }

    /// <summary>Days between ordering from the supplier and receiving the goods (at least 1).</summary>
    /// <example>7</example>
    public int LeadTimeDays { get; init; }

    /// <summary>Service level in percent: 90, 95, 97.5 or 99. Defaults to 95.</summary>
    /// <example>95</example>
    public decimal? ServiceLevel { get; init; }

    /// <summary>Purchase quantities are rounded up to this multiple. Defaults to 1.</summary>
    /// <example>50</example>
    public int? PackMultiple { get; init; }

    /// <summary>Daily demand used while the product has less than 30 days of sales history.</summary>
    /// <example>12.5</example>
    public decimal? ManualDailyDemand { get; init; }

    public CreateProductCommand ToCommand() =>
        new(Sku, Name, UnitCost, LeadTimeDays, ServiceLevel, PackMultiple, ManualDailyDemand);
}

/// <summary>
/// Replaces the editable fields of a product (PUT semantics): an omitted optional field goes back
/// to its default (service level 95, pack multiple 1, no manual demand). The SKU never changes.
/// </summary>
public sealed record UpdateProductRequest
{
    /// <summary>Product name, up to 200 characters.</summary>
    /// <example>Parafuso sextavado M8 x 50 mm zincado</example>
    public required string Name { get; init; }

    /// <summary>Unit cost, greater than zero, with up to 4 decimal places.</summary>
    /// <example>1.32</example>
    public decimal UnitCost { get; init; }

    /// <summary>Days between ordering from the supplier and receiving the goods (at least 1).</summary>
    /// <example>10</example>
    public int LeadTimeDays { get; init; }

    /// <summary>Service level in percent: 90, 95, 97.5 or 99. Defaults to 95.</summary>
    /// <example>97.5</example>
    public decimal? ServiceLevel { get; init; }

    /// <summary>Purchase quantities are rounded up to this multiple. Defaults to 1.</summary>
    /// <example>50</example>
    public int? PackMultiple { get; init; }

    /// <summary>Daily demand used while the product has less than 30 days of sales history.</summary>
    /// <example>12.5</example>
    public decimal? ManualDailyDemand { get; init; }

    public UpdateProductCommand ToCommand(Guid id) =>
        new(id, Name, UnitCost, LeadTimeDays, ServiceLevel, PackMultiple, ManualDailyDemand);
}

public sealed record ProductResponse
{
    /// <example>0193a8f2-6c1e-7a4b-9d3e-2f6b8c0a1e57</example>
    public Guid Id { get; init; }

    /// <example>PAR-M8-50</example>
    public required string Sku { get; init; }

    /// <example>Parafuso sextavado M8 x 50 mm</example>
    public required string Name { get; init; }

    /// <example>1.25</example>
    public decimal UnitCost { get; init; }

    /// <example>7</example>
    public int LeadTimeDays { get; init; }

    /// <summary>Service level in percent.</summary>
    /// <example>95</example>
    public decimal ServiceLevel { get; init; }

    /// <example>50</example>
    public int PackMultiple { get; init; }

    /// <example>12.5</example>
    public decimal? ManualDailyDemand { get; init; }

    internal static ProductResponse From(Product product) => new()
    {
        Id = product.Id,
        Sku = product.Sku.Value,
        Name = product.Name,
        UnitCost = product.UnitCost,
        LeadTimeDays = product.LeadTimeDays,
        ServiceLevel = product.ServiceLevel.Percentage,
        PackMultiple = product.PackMultiple,
        ManualDailyDemand = product.ManualDailyDemand,
    };
}
