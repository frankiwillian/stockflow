using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Infrastructure.Messaging;

namespace StockFlow.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.EventType).HasMaxLength(OutboxMessage.EventTypeMaxLength);
        builder.Property(m => m.CorrelationId).HasMaxLength(OutboxMessage.CorrelationIdMaxLength);

        // Only the pending events, which are few: the Worker reads them every 2 s, in this order.
        builder.HasIndex(m => m.Id).HasFilter("[PublishedAt] IS NULL");

        // Cleanup of the old ones.
        builder.HasIndex(m => m.PublishedAt);
    }
}
