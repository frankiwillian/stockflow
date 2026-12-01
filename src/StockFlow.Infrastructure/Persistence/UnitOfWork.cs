using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;

namespace StockFlow.Infrastructure.Persistence;

/// <summary>
/// One SaveChanges per use case (atomic, and safe with the retrying execution strategy).
/// Translates database conflicts into <see cref="ConflictException"/> so callers never see SQL errors.
/// </summary>
internal sealed class UnitOfWork(StockFlowDbContext context) : IUnitOfWork
{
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
            throw new ConflictException(
                "stock.concurrency_conflict",
                "The stock was changed by another request. Read the balance again and retry.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql)
        {
            var code = sql.Message.Contains("IX_Products_Sku", StringComparison.Ordinal)
                ? "product.duplicate_sku"
                : "conflict.duplicate_key";

            throw new ConflictException(code, "A record with the same key already exists.", exception);
        }
    }
}
