using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Messaging;
using StockFlow.Infrastructure.Persistence.Configurations;

namespace StockFlow.Infrastructure.Persistence;

public sealed class StockFlowDbContext(DbContextOptions<StockFlowDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockItem> StockItems => Set<StockItem>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();

    public DbSet<PurchaseSuggestion> PurchaseSuggestions => Set<PurchaseSuggestion>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>(SalesOrderConfiguration.NumberSequence);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StockFlowDbContext).Assembly);
    }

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
