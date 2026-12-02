using StockFlow.Domain.Stock;

namespace StockFlow.Application.Stock;

public sealed record RegisterMovementRequest
{
    /// <summary>
    /// Inbound (adds stock), Outbound (removes available stock) or Adjustment (inventory correction by difference).
    /// Sale is not accepted here: sales leave stock by shipping a sales order.
    /// </summary>
    /// <example>Inbound</example>
    public StockMovementType? Type { get; init; }

    /// <summary>Positive quantity for Inbound and Outbound; signed difference (not zero) for Adjustment.</summary>
    /// <example>100</example>
    public int Quantity { get; init; }

    /// <summary>Why the stock changed. Required for adjustments, up to 500 characters.</summary>
    /// <example>Recebimento do fornecedor</example>
    public string? Reason { get; init; }

    /// <summary>Source document, such as an invoice number, up to 50 characters.</summary>
    /// <example>NF-12345</example>
    public string? SourceDocument { get; init; }

    public RegisterStockMovementCommand ToCommand(Guid productId) =>
        new(productId, Type, Quantity, Reason, SourceDocument);
}

public sealed record StockBalanceResponse
{
    /// <example>0193a8f2-6c1e-7a4b-9d3e-2f6b8c0a1e57</example>
    public Guid ProductId { get; init; }

    /// <summary>Physical quantity in stock.</summary>
    /// <example>120</example>
    public int OnHand { get; init; }

    /// <summary>Quantity committed to orders not shipped yet.</summary>
    /// <example>0</example>
    public int Reserved { get; init; }

    /// <summary>On hand minus reserved.</summary>
    /// <example>120</example>
    public int Available { get; init; }

    internal static StockBalanceResponse From(StockItem item) => new()
    {
        ProductId = item.ProductId,
        OnHand = item.OnHand,
        Reserved = item.Reserved,
        Available = item.Available,
    };
}

public sealed record StockMovementResponse
{
    /// <example>0193a8f3-1d2c-7e4f-8a9b-3c4d5e6f7a8b</example>
    public Guid Id { get; init; }

    /// <example>Inbound</example>
    public StockMovementType Type { get; init; }

    /// <summary>Signed change to the on-hand balance.</summary>
    /// <example>100</example>
    public int Quantity { get; init; }

    /// <summary>On-hand balance right after this movement.</summary>
    /// <example>120</example>
    public int BalanceAfter { get; init; }

    /// <example>2026-12-01T10:30:00-03:00</example>
    public DateTimeOffset OccurredAt { get; init; }

    /// <example>anonymous</example>
    public required string User { get; init; }

    /// <example>Recebimento do fornecedor</example>
    public string? Reason { get; init; }

    /// <example>NF-12345</example>
    public string? SourceDocument { get; init; }

    internal static StockMovementResponse From(StockMovement movement) => new()
    {
        Id = movement.Id,
        Type = movement.Type,
        Quantity = movement.Quantity,
        BalanceAfter = movement.BalanceAfter,
        OccurredAt = movement.OccurredAt,
        User = movement.User,
        Reason = movement.Reason,
        SourceDocument = movement.SourceDocument,
    };
}

public sealed record MovementRegisteredResponse(StockMovementResponse Movement, StockBalanceResponse Balance);
