using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Products;
using StockFlow.Domain.Replenishment;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class ProductIndicatorsConfiguration : IEntityTypeConfiguration<ProductIndicators>
{
    // The divisions of the formulas do not end, and six places are the ones that count before rounding up.
    private const int DemandPrecision = 28;
    private const int DemandScale = 6;

    public void Configure(EntityTypeBuilder<ProductIndicators> builder)
    {
        builder.ToTable("ProductIndicators");

        // One row per product, so two runs at once cannot store it twice.
        builder.HasKey(i => i.ProductId);
        builder.Property(i => i.ProductId).ValueGeneratedNever();
        builder.OwnedByTenant();

        builder.Property(i => i.AverageDailyDemand).HasPrecision(DemandPrecision, DemandScale);
        builder.Property(i => i.DemandStandardDeviation).HasPrecision(DemandPrecision, DemandScale);
        builder.Property(i => i.DemandSource).HasConversion<byte>();
        builder.Property(i => i.SafetyStock);
        builder.Property(i => i.ReorderPoint);
        builder.Property(i => i.EconomicOrderQuantity);
        builder.Property(i => i.AbcClass).HasConversion<byte>();
        builder.Property(i => i.CalculatedAt);

        // Calculated from the product, so they go with it.
        builder.HasOne<Product>()
            .WithOne()
            .HasForeignKey<ProductIndicators>(i => i.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
