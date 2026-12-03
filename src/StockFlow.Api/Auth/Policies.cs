using StockFlow.Domain.Users;

namespace StockFlow.Api.Auth;

/// <summary>What each role can do (docs/produto/visao.md). Every endpoint names one of these or is open on purpose.</summary>
internal static class Policies
{
    /// <summary>Products, balances, movements and orders, only to read. Everyone needs them.</summary>
    public const string Read = "Read";

    public const string MoveStock = "MoveStock";

    public const string ManageSalesOrders = "ManageSalesOrders";

    public const string ManageProducts = "ManageProducts";

    /// <summary>The replenishment status and the purchase suggestions.</summary>
    public const string Purchase = "Purchase";

    public const string ViewReports = "ViewReports";

    public static readonly IReadOnlyDictionary<string, IReadOnlyList<UserRole>> Roles =
        new Dictionary<string, IReadOnlyList<UserRole>>
        {
            [Read] = [UserRole.Operator, UserRole.Buyer, UserRole.Manager],
            [MoveStock] = [UserRole.Operator, UserRole.Manager],
            [ManageSalesOrders] = [UserRole.Operator, UserRole.Manager],
            [ManageProducts] = [UserRole.Buyer, UserRole.Manager],
            [Purchase] = [UserRole.Buyer, UserRole.Manager],
            [ViewReports] = [UserRole.Manager],
        };

    /// <summary>Requires the policy and documents the answers of who does not meet it.</summary>
    public static RouteHandlerBuilder RequirePolicy(this RouteHandlerBuilder endpoint, string policy) => endpoint
        .RequireAuthorization(policy)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden);
}
