using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Companies;
using StockFlow.Domain.Users;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.HasOne<Company>().WithMany().HasForeignKey(u => u.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(u => u.UserName).HasMaxLength(User.UserNameMaxLength);
        builder.Property(u => u.Role).HasConversion<byte>();
        builder.Property(u => u.PasswordHash).HasMaxLength(256);
        builder.Property(u => u.CreatedAt);

        // In the whole system, because the login does not ask for the company.
        builder.HasIndex(u => u.UserName).IsUnique();
    }
}
