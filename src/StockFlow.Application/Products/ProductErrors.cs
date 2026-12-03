using StockFlow.Application.Common;
using StockFlow.Domain.Products;

namespace StockFlow.Application.Products;

internal static class ProductErrors
{
    public static NotFoundException NotFound(Guid id) =>
        new("product.not_found", $"Product '{id}' was not found.");

    public static ConflictException DuplicateSku(Sku sku) =>
        new("product.duplicate_sku", $"A product with SKU '{sku}' already exists.");

    public static ConflictException HasMovements() =>
        new("product.has_movements", "Products with stock movements cannot be deleted.");

    public static ConflictException HasApprovedPurchase() =>
        new("product.has_approved_purchase", "Products with an approved purchase cannot be deleted.");
}
