using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Products;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    /// <summary>Name of the unique SKU index; the unit of work uses it to report duplicate SKUs.</summary>
    public const string SkuIndexName = "IX_Products_TenantId_Sku";

    private static readonly int DecimalScale = Product.MaxDecimalPlaces;

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.OwnedByTenant();

        builder.Property(p => p.Sku)
            .HasConversion(sku => sku.Value, value => Sku.Create(value))
            .HasMaxLength(Sku.MaxLength)
            .IsUnicode(false)
            .IsRequired();
        builder.HasIndex(TenantOwnership.TenantId, nameof(Product.Sku)).IsUnique().HasDatabaseName(SkuIndexName);

        builder.Property(p => p.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(p => p.UnitCost).HasPrecision(18, DecimalScale);
        builder.Property(p => p.LeadTimeDays);

        builder.Property(p => p.ServiceLevel)
            .HasConversion(level => level.Percentage, value => ServiceLevel.FromPercentage(value))
            .HasColumnName("ServiceLevelPercentage")
            .HasPrecision(4, 1);

        builder.Property(p => p.PackMultiple);
        builder.Property(p => p.ManualDailyDemand).HasPrecision(18, DecimalScale);
    }
}
