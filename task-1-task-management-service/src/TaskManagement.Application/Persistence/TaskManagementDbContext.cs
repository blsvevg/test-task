using Microsoft.EntityFrameworkCore;
using TaskManagement.Domain;

namespace TaskManagement.Application.Persistence;

/// <summary>
/// Database of the task service.
/// </summary>
/// <param name="options">Connection and provider settings.</param>
internal sealed class TaskManagementDbContext(DbContextOptions<TaskManagementDbContext> options) : DbContext(options)
{
    /// <summary>Tasks.</summary>
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    /// <summary>Events waiting to be published, and recently published ones.</summary>
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>Create requests that were already handled.</summary>
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TaskManagementDbContext).Assembly);
}
