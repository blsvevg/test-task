using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TaskManagement.Application.Persistence.Configurations;

/// <summary>
/// Maps <see cref="OutboxMessage"/> to the table <c>outbox_messages</c>.
/// </summary>
internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    /// <summary>Name of the index that allows one event per task version. Used to recognise conflicting writes.</summary>
    public const string TaskVersionIndexName = "ix_outbox_messages_task_id_task_version";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).UseIdentityAlwaysColumn();
        builder.Property(message => message.Payload).HasColumnType("jsonb");
        builder.Property(message => message.TraceParent).HasMaxLength(OutboxMessage.TraceParentMaxLength);
        builder.Property(message => message.LastError).HasMaxLength(OutboxMessage.LastErrorMaxLength);

        // Finds the next events to publish. Stays small, because published rows are not part of it.
        builder.HasIndex(message => message.Id)
            .HasDatabaseName("ix_outbox_messages_unpublished")
            .HasFilter("processed_at IS NULL");

        // Finds earlier events of the same task, and guarantees one event per version.
        builder.HasIndex(message => new { message.TaskId, message.TaskVersion })
            .IsUnique()
            .HasDatabaseName(TaskVersionIndexName);

        // Finds old rows to purge.
        builder.HasIndex(message => message.ProcessedAt).HasFilter("processed_at IS NOT NULL");
    }
}
