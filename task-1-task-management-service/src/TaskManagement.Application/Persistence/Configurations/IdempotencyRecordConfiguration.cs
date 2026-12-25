using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TaskManagement.Application.Persistence.Configurations;

/// <summary>
/// Maps <see cref="IdempotencyRecord"/> to the table <c>idempotency_records</c>.
/// </summary>
internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    /// <summary>Name of the primary key. Used to recognise a duplicate request.</summary>
    public const string PrimaryKeyName = "pk_idempotency_records";

    private const int HashLength = 64;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("idempotency_records");
        builder.HasKey(record => record.KeyHash).HasName(PrimaryKeyName);
        builder.Property(record => record.KeyHash).HasMaxLength(HashLength);
        builder.Property(record => record.RequestHash).HasMaxLength(HashLength);
        builder.HasIndex(record => record.CreatedAt);
    }
}
