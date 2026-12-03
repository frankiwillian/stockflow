namespace StockFlow.Domain.Users;

/// <summary>What a person does in the company, which decides what they can do here (docs/produto/visao.md).</summary>
public enum UserRole : byte
{
    /// <summary>Operador: moves stock and takes care of the sales orders.</summary>
    Operator = 1,

    /// <summary>Comprador: keeps the products and decides what to buy.</summary>
    Buyer = 2,

    /// <summary>Gestor: can do everything.</summary>
    Manager = 3,
}
