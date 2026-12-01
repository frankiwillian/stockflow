using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence;

public sealed class StockFlowDbContext(DbContextOptions<StockFlowDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockItem> StockItems => Set<StockItem>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureMovementsAreAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureMovementsAreAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StockFlowDbContext).Assembly);

    /// <summary>Stock movements are an audit trail: they can be inserted, never changed or deleted.</summary>
    private void EnsureMovementsAreAppendOnly()
    {
        ChangeTracker.DetectChanges();

        if (ChangeTracker.Entries<StockMovement>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Stock movements are append-only: they cannot be updated or deleted.");
        }
    }
}
