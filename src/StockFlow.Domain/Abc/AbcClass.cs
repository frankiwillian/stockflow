namespace StockFlow.Domain.Abc;

/// <summary>
/// How much a product weighs in the consumption of the period (docs/produto/visao.md). It comes from the part of the
/// total value accumulated before the product, so a class can go over its line by the product that crosses it.
/// </summary>
public enum AbcClass
{
    /// <summary>Less than 80% accumulated before the product.</summary>
    A = 1,

    /// <summary>From 80% to less than 95% accumulated before the product.</summary>
    B = 2,

    /// <summary>95% or more accumulated before the product, and every product without sales in the period.</summary>
    C = 3,
}
