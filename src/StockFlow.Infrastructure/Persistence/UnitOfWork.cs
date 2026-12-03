using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Persistence.Configurations;

namespace StockFlow.Infrastructure.Persistence;

/// <summary>
/// One SaveChanges per use case (atomic, and safe with the retrying execution strategy).
/// Translates database conflicts into <see cref="ConflictException"/> so callers never see SQL errors.
/// </summary>
internal sealed class UnitOfWork(StockFlowDbContext context) : IUnitOfWork
{
    private const int ForeignKeyViolation = 547;
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            var code = exception.Entries.Any(e => e.Entity is StockItem) ? "stock.concurrency_conflict"
                : exception.Entries.Any(e => e.Entity is SalesOrder) ? "sales_order.concurrency_conflict"
                : exception.Entries.Any(e => e.Entity is PurchaseSuggestion) ? "purchase_suggestion.concurrency_conflict"
                : exception.Entries.Any(e => e.Entity is UserSession) ? "auth.concurrency_conflict"
                : "concurrency_conflict";

            throw new ConflictException(code, "The data was changed by another request. Read it again and retry.", exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException sql)
        {
            throw sql.Number switch
            {
                UniqueIndexViolation or UniqueConstraintViolation when sql.Message.Contains(ProductConfiguration.SkuIndexName, StringComparison.Ordinal) =>
                    new ConflictException("product.duplicate_sku", "A product with the same SKU already exists.", exception),
                UniqueIndexViolation or UniqueConstraintViolation =>
                    new ConflictException("conflict.duplicate_key", "A record with the same key already exists.", exception),
                ForeignKeyViolation =>
                    new ConflictException("conflict.related_records", "The change conflicts with related records.", exception),
                _ => exception,
            };
        }
    }
}
