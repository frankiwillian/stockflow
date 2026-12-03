using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Users;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    /// <summary>Shadow property: optimistic concurrency stays out of the domain model.</summary>
    public const string RowVersion = "RowVersion";

    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable("UserSessions");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.UserId);
        builder.Property(s => s.TokenHash).HasMaxLength(RefreshToken.HashLength).IsFixedLength();
        builder.Property(s => s.CreatedAt);
        builder.Property(s => s.ExpiresAt);
        builder.Property(s => s.RevokedAt);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The same token used twice at once cannot be traded twice.
        builder.Property<byte[]>(RowVersion).IsRowVersion();
    }
}
