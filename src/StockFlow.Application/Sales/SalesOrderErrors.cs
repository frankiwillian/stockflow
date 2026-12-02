using StockFlow.Application.Common;

namespace StockFlow.Application.Sales;

internal static class SalesOrderErrors
{
    public static NotFoundException NotFound(Guid id) =>
        new("sales_order.not_found", $"Sales order '{id}' was not found.");
}
