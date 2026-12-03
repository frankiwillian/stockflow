using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Domain.Companies;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Replenishment;
using StockFlow.Domain.Sales;
using StockFlow.Domain.Stock;
using StockFlow.Domain.Users;
using StockFlow.Infrastructure.Messaging;

namespace StockFlow.Infrastructure.Persistence;

public sealed class StockFlowDbContext(DbContextOptions<StockFlowDbContext> options, TenantContext tenant) : DbContext(options)
{
    /// <summary>The only company whose records this context reads and saves.</summary>
    /// <exception cref="InvalidOperationException">The scope has no company.</exception>
    public Guid TenantId => tenant.TenantId;

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockItem> StockItems => Set<StockItem>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();

    public DbSet<PurchaseSuggestion> PurchaseSuggestions => Set<PurchaseSuggestion>();

    public DbSet<ProductIndicators> ProductIndicators => Set<ProductIndicators>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CheckChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CheckChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StockFlowDbContext).Assembly);
        modelBuilder.FilterByTenant(this);
    }

    private void CheckChanges()
    {
        ChangeTracker.DetectChanges();
        EnsureMovementsAreAppendOnly();
        ChangeTracker.ApplyTenant(this);
    }

    /// <summary>Stock movements are an audit trail: they can be inserted, never changed or deleted.</summary>
    private void EnsureMovementsAreAppendOnly()
    {
        if (ChangeTracker.Entries<StockMovement>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Stock movements are append-only: they cannot be updated or deleted.");
        }
    }
}
