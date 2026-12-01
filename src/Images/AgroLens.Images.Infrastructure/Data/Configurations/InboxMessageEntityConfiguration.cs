using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgroLens.Images.Infrastructure.Data.Configurations;

internal sealed class InboxMessageEntityConfiguration : IEntityTypeConfiguration<InboxMessageEntity>
{
    public void Configure(EntityTypeBuilder<InboxMessageEntity> builder)
    {
        builder.ToTable("inbox_messages");

        builder.HasKey(m => new { m.MessageId, m.Consumer });

        builder.Property(m => m.MessageId)
            .HasColumnName("message_id")
            .ValueGeneratedNever();

        builder.Property(m => m.Consumer)
            .HasColumnName("consumer");

        builder.Property(m => m.ProcessedAt)
            .HasColumnName("processed_at");

        builder.HasIndex(m => new { m.MessageId, m.Consumer })
            .HasDatabaseName("IX_inbox_messages_message_consumer")
            .IsUnique();
    }
}
