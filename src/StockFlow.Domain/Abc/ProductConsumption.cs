using StockFlow.Domain.Products;

namespace StockFlow.Domain.Abc;

/// <summary>What the sales of one product were worth in the period, at cost.</summary>
public sealed record ProductConsumption
{
    /// <param name="productId">Product.</param>
    /// <param name="sku">Breaks ties, so the curve always comes in the same order.</param>
    /// <param name="value">Quantity sold × unit cost. Zero when the product did not sell, never negative.</param>
    public ProductConsumption(Guid productId, Sku sku, decimal value)
    {
        ArgumentNullException.ThrowIfNull(sku);
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ProductId = productId;
        Sku = sku;
        Value = value;
    }

    public Guid ProductId { get; }

    public Sku Sku { get; }

    public decimal Value { get; }
}
