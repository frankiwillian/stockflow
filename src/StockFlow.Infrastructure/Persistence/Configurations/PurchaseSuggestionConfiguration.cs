using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Products;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class PurchaseSuggestionConfiguration : IEntityTypeConfiguration<PurchaseSuggestion>
{
    /// <summary>Shadow property: optimistic concurrency stays out of the domain model.</summary>
    public const string RowVersion = "RowVersion";

    public void Configure(EntityTypeBuilder<PurchaseSuggestion> builder)
    {
        builder.ToTable("PurchaseSuggestions", table =>
            table.HasCheckConstraint("CK_PurchaseSuggestions_Quantity_Positive", "[Quantity] > 0"));

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.OwnedByTenant();

        builder.Property(s => s.ProductId);
        builder.Property(s => s.Quantity);
        builder.Property(s => s.Available);
        builder.Property(s => s.ReorderPoint);
        builder.Property(s => s.Status).HasConversion<byte>();
        builder.Property(s => s.CreatedAt);
        builder.Property(s => s.DecidedAt);
        builder.Property(s => s.DecidedBy).HasMaxLength(PurchaseSuggestion.UserMaxLength);

        // Only a product that never moved stock can be deleted, and the nightly job can suggest buying one.
        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(s => s.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // The list of a company, newest first.
        builder.HasIndex(TenantOwnership.TenantId, nameof(PurchaseSuggestion.CreatedAt));

        // At most one open suggestion per product, even with two Workers.
        builder.HasIndex(s => s.ProductId).IsUnique().HasFilter("[Status] = 1");

        // Approving and rejecting at once cannot both win.
        builder.Property<byte[]>(RowVersion).IsRowVersion();
    }
}
