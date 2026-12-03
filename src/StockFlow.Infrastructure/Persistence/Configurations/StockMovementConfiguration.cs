using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("StockMovements");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.OwnedByTenant();

        // Properties are get-only in the domain, so each one is mapped explicitly (EF uses the backing fields).
        builder.Property(m => m.StockItemId);
        builder.Property(m => m.ProductId);
        builder.Property(m => m.Type).HasConversion<byte>();
        builder.Property(m => m.Quantity);
        builder.Property(m => m.BalanceAfter);
        builder.Property(m => m.OccurredAt);
        builder.Property(m => m.User).HasMaxLength(StockMovement.UserMaxLength).IsRequired();
        builder.Property(m => m.Reason).HasMaxLength(StockMovement.ReasonMaxLength);
        builder.Property(m => m.SourceDocument).HasMaxLength(StockMovement.SourceDocumentMaxLength);

        builder.HasOne<StockItem>()
            .WithMany()
            .HasForeignKey(m => m.StockItemId)
            .OnDelete(DeleteBehavior.Restrict);

        // ProductId is denormalized for reports; the FK keeps the audit trail consistent.
        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(m => m.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // Paged history of one item, newest first (S1-04). The owner goes along because the filter reads it.
        builder.HasIndex(m => new { m.StockItemId, m.OccurredAt }).IncludeProperties(TenantOwnership.TenantId);

        // Sales of a company in a period, summed by product (S2-04). The included columns answer the query without reading the table.
        builder.HasIndex(TenantOwnership.TenantId, nameof(StockMovement.Type), nameof(StockMovement.OccurredAt))
            .IncludeProperties(nameof(StockMovement.ProductId), nameof(StockMovement.Quantity));
    }
}
