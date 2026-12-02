using StockFlow.Domain.Sales;

namespace StockFlow.Application.Sales;

public sealed record CreateSalesOrderRequest
{
    /// <summary>Who is buying, up to 200 characters.</summary>
    /// <example>Loja Centro</example>
    public required string CustomerName { get; init; }

    /// <summary>One line per product, from 1 to 100 lines. A product cannot appear twice.</summary>
    public IReadOnlyList<SalesOrderLine>? Items { get; init; }

    public CreateSalesOrderCommand ToCommand() => new(CustomerName, Items);
}

/// <summary>A product of the order and the quantity sold.</summary>
public sealed record SalesOrderLine
{
    /// <example>0193a8f2-6c1e-7a4b-9d3e-2f6b8c0a1e57</example>
    public Guid ProductId { get; init; }

    /// <summary>Units sold, greater than zero.</summary>
    /// <example>3</example>
    public int Quantity { get; init; }
}

public sealed record SalesOrderResponse
{
    /// <example>0193a8f4-2b7c-7d1e-9f0a-4b5c6d7e8f90</example>
    public Guid Id { get; init; }

    /// <summary>Sequential order number.</summary>
    /// <example>123</example>
    public int Number { get; init; }

    /// <summary>The order number as a document: the source document of the order's stock movements.</summary>
    /// <example>SO-000123</example>
    public required string DocumentNumber { get; init; }

    /// <example>Loja Centro</example>
    public required string CustomerName { get; init; }

    /// <summary>
    /// Created, AwaitingStock (some item had no available stock, so nothing is reserved),
    /// Reserved, Shipped or Cancelled.
    /// </summary>
    /// <example>Reserved</example>
    public SalesOrderStatus Status { get; init; }

    public required IReadOnlyList<SalesOrderLine> Items { get; init; }

    /// <example>2026-12-02T09:00:00-03:00</example>
    public DateTimeOffset CreatedAt { get; init; }

    /// <example>anonymous</example>
    public required string CreatedBy { get; init; }

    /// <summary>When the status last changed.</summary>
    /// <example>2026-12-02T09:00:00-03:00</example>
    public DateTimeOffset StatusChangedAt { get; init; }

    /// <summary>Who changed the status last.</summary>
    /// <example>anonymous</example>
    public required string StatusChangedBy { get; init; }

    internal static SalesOrderResponse From(SalesOrder order) => new()
    {
        Id = order.Id,
        Number = order.Number,
        DocumentNumber = order.DocumentNumber,
        CustomerName = order.CustomerName,
        Status = order.Status,
        Items = [.. order.Items.Select(i => new SalesOrderLine { ProductId = i.ProductId, Quantity = i.Quantity })],
        CreatedAt = order.CreatedAt,
        CreatedBy = order.CreatedBy,
        StatusChangedAt = order.StatusChangedAt,
        StatusChangedBy = order.StatusChangedBy,
    };
}
