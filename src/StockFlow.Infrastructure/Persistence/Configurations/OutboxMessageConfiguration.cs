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

        // Serves both the pending events (null, in Id order, because the key is part of the index) and the cleanup.
        builder.HasIndex(m => m.PublishedAt);
    }
}
