namespace StockFlow.Domain.Abc;

/// <summary>How much a product weighs in the consumption of the period (docs/produto/visao.md).</summary>
public enum AbcClass
{
    /// <summary>The few products that make up the first 80% of the consumption value.</summary>
    A = 1,

    /// <summary>From 80% to 95%.</summary>
    B = 2,

    /// <summary>The last 5%, and every product without sales in the period.</summary>
    C = 3,
}
