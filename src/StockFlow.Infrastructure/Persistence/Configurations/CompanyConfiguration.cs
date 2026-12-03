using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Companies;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public const string Table = "Companies";

    /// <summary>
    /// Shadow property: the number of the last sales order. The domain only receives the next one
    /// (ISalesOrderRepository.NextNumberAsync).
    /// </summary>
    public const string LastSalesOrderNumber = "LastSalesOrderNumber";

    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable(Table);

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).HasMaxLength(Company.NameMaxLength);
        builder.Property(c => c.CreatedAt);
        builder.Property<int>(LastSalesOrderNumber);

        builder.HasIndex(c => c.Name).IsUnique();
    }
}
