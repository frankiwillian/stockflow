using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class StockItemConfiguration : IEntityTypeConfiguration<StockItem>
{
    /// <summary>Shadow property: optimistic concurrency stays out of the domain model.</summary>
    public const string RowVersion = "RowVersion";

    public void Configure(EntityTypeBuilder<StockItem> builder)
    {
        builder.ToTable("StockItems", table =>
        {
            table.HasCheckConstraint("CK_StockItems_OnHand_NonNegative", "[OnHand] >= 0");
            table.HasCheckConstraint("CK_StockItems_Reserved_WithinOnHand", "[Reserved] >= 0 AND [Reserved] <= [OnHand]");
        });

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.OwnedByTenant();
        builder.Property(i => i.ProductId);

        builder.HasOne<Product>()
            .WithOne()
            .HasForeignKey<StockItem>(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(i => i.OnHand);
        builder.Property(i => i.Reserved);
        builder.Ignore(i => i.Available);

        builder.Property<byte[]>(RowVersion).IsRowVersion();
    }
}
