using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Stock;
using StockFlow.Domain.Products;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Sales;

public interface ISalesOrderRepository
{
    /// <summary>The order with its items, tracked for changes.</summary>
    Task<SalesOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Orders with any of the products that have no reservation yet, oldest first and tracked for changes. Includes
    /// the ones just created: if stock arrives while a new order is being evaluated, one of the two reserves it.
    /// </summary>
    Task<IReadOnlyList<SalesOrder>> ListPendingReservationAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);

    /// <summary>Orders without their items, newest first, optionally of one status only.</summary>
    Task<PagedResult<SalesOrderSummaryResponse>> ListAsync(SalesOrderStatus? status, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Next order number of the company. A number taken by a save that fails is lost: gaps are expected.</summary>
    Task<int> NextNumberAsync(CancellationToken cancellationToken);

    void Add(SalesOrder order);
}

internal static class SalesOrderRepositoryExtensions
{
    public static async Task<SalesOrder> GetRequiredAsync(
        this ISalesOrderRepository orders,
        Guid id,
        CancellationToken cancellationToken) =>
        await orders.GetByIdAsync(id, cancellationToken) ?? throw SalesOrderErrors.NotFound(id);

    /// <summary>The stock items of the order's products, which the order reserves, ships or releases.</summary>
    public static Task<IReadOnlyList<StockItem>> ListForAsync(
        this IStockRepository stock,
        SalesOrder order,
        CancellationToken cancellationToken) =>
        stock.ListByProductIdsAsync([.. order.Items.Select(i => i.ProductId)], cancellationToken);

    /// <summary>The order's products, which give the items a SKU and a name in the answer.</summary>
    public static Task<IReadOnlyList<Product>> ListForAsync(
        this IProductRepository products,
        SalesOrder order,
        CancellationToken cancellationToken) =>
        products.ListByIdsAsync([.. order.Items.Select(i => i.ProductId)], cancellationToken);
}
