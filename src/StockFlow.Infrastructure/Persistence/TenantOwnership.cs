using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Companies;

namespace StockFlow.Infrastructure.Persistence;

/// <summary>
/// The company that owns each record (ADR 0010). It stays out of the domain model: an entity is given an owner
/// when it is saved, and every query only sees the records of the company in the scope.
/// </summary>
internal static class TenantOwnership
{
    /// <summary>Shadow property of every entity that belongs to a company.</summary>
    public const string TenantId = "TenantId";

    /// <summary>Gives the entity an owner. The filter comes with it (<see cref="FilterByTenant"/>).</summary>
    public static void OwnedByTenant<T>(this EntityTypeBuilder<T> builder)
        where T : class
    {
        builder.Property<Guid>(TenantId);
        builder.HasOne<Company>().WithMany().HasForeignKey(TenantId).OnDelete(DeleteBehavior.Restrict);
    }

    public static bool IsOwnedByTenant(this IReadOnlyEntityType entityType) =>
        entityType.FindProperty(TenantId) is { } property && property.IsShadowProperty();

    /// <summary>Adds `TenantId = context.TenantId` to every query on an entity with an owner.</summary>
    public static void FilterByTenant(this ModelBuilder modelBuilder, StockFlowDbContext context)
    {
        // EF Core replaces the context in the filter with the one that runs each query.
        var current = Expression.Property(Expression.Constant(context), nameof(StockFlowDbContext.TenantId));

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(type => type.IsOwnedByTenant()).ToList())
        {
            var entity = Expression.Parameter(entityType.ClrType, "entity");
            var owner = Expression.Call(typeof(EF), nameof(EF.Property), [typeof(Guid)], entity, Expression.Constant(TenantId));
            entityType.SetQueryFilter(Expression.Lambda(Expression.Equal(owner, current), entity));
        }
    }

    /// <summary>Gives new records to the company in the scope, and refuses to change those of another.</summary>
    /// <exception cref="InvalidOperationException">A record belongs to another company, or the scope has none.</exception>
    public static void ApplyTenant(this ChangeTracker changeTracker, StockFlowDbContext context)
    {
        var changes = changeTracker.Entries().Where(entry =>
            entry.State is (EntityState.Added or EntityState.Modified or EntityState.Deleted) && entry.Metadata.IsOwnedByTenant());

        foreach (var entry in changes)
        {
            var owner = entry.Property(TenantId);
            if (entry.State is EntityState.Added && owner.CurrentValue is Guid value && value == Guid.Empty)
            {
                owner.CurrentValue = context.TenantId;
            }

            // The original value too: moving a record to this company would be taking it.
            if (!context.TenantId.Equals(owner.CurrentValue)
                || (entry.State is not EntityState.Added && !context.TenantId.Equals(owner.OriginalValue)))
            {
                throw new InvalidOperationException($"The {entry.Metadata.ClrType.Name} belongs to another company.");
            }
        }
    }
}
