using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskManagement.Domain;

namespace TaskManagement.Application.Persistence.Configurations;

/// <summary>
/// Maps <see cref="TaskItem"/> to the table <c>tasks</c>.
/// </summary>
internal sealed class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("tasks", table =>
            table.HasCheckConstraint("ck_tasks_status", "status IN ('New', 'InProgress', 'Completed')"));

        builder.HasKey(task => task.Id);
        builder.Property(task => task.Id).ValueGeneratedNever();
        builder.Property(task => task.Title).HasMaxLength(TaskItem.TitleMaxLength);
        builder.Property(task => task.Description).HasMaxLength(TaskItem.DescriptionMaxLength);
        builder.Property(task => task.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(task => task.CreatedAt);
        builder.Property(task => task.UpdatedAt);
        builder.Property(task => task.Version).IsConcurrencyToken();

        // Serve the paged list, with and without the status filter.
        builder.HasIndex(task => new { task.CreatedAt, task.Id }).IsDescending();
        builder.HasIndex(task => new { task.Status, task.CreatedAt, task.Id }).IsDescending(false, true, true);
    }
}
