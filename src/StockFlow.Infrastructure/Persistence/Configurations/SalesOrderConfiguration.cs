using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Products;
using StockFlow.Domain.Sales;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    /// <summary>Database sequence that numbers the orders (SO-000001, SO-000002...).</summary>
    public const string NumberSequence = "SalesOrderNumbers";

    /// <summary>Shadow property: optimistic concurrency stays out of the domain model.</summary>
    public const string RowVersion = "RowVersion";

    public void Configure(EntityTypeBuilder<SalesOrder> builder)
    {
        builder.ToTable("SalesOrders");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        // The number comes from the sequence before the order is created (ISalesOrderRepository.NextNumberAsync).
        builder.Property(o => o.Number).ValueGeneratedNever();
        builder.HasIndex(o => o.Number).IsUnique();
        builder.Ignore(o => o.DocumentNumber);
        builder.Ignore(o => o.IsPendingReservation);

        builder.Property(o => o.CustomerName).HasMaxLength(SalesOrder.CustomerNameMaxLength).IsRequired();
        builder.Property(o => o.Status).HasConversion<byte>();
        builder.Property(o => o.CreatedAt);
        builder.Property(o => o.CreatedBy).HasMaxLength(SalesOrder.UserMaxLength).IsRequired();
        builder.Property(o => o.StatusChangedAt);
        builder.Property(o => o.StatusChangedBy).HasMaxLength(SalesOrder.UserMaxLength).IsRequired();

        // The few orders still without a reservation (Created and AwaitingStock). Read every time stock arrives.
        builder.HasIndex(o => o.Status).HasFilter("[Status] IN (1, 2)");

        // Two requests changing the same order (ship and cancel, say) cannot both win.
        builder.Property<byte[]>(RowVersion).IsRowVersion();

        // Items belong to the order: loaded with it, never changed after creation.
        builder.OwnsMany(o => o.Items, items =>
        {
            items.ToTable("SalesOrderItems", table =>
                table.HasCheckConstraint("CK_SalesOrderItems_Quantity_Positive", "[Quantity] > 0"));

            items.WithOwner().HasForeignKey("SalesOrderId");

            // One line per product, also enforced by the key.
            items.HasKey("SalesOrderId", nameof(SalesOrderItem.ProductId));
            items.Property(i => i.ProductId);
            items.Property(i => i.Quantity);

            items.HasOne<Product>()
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
