using TaskManagement.Domain;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Read-only copy of a task.
/// </summary>
/// <param name="Id">Unique identifier.</param>
/// <param name="Title">Title.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Status">Current status.</param>
/// <param name="CreatedAt">Creation time in UTC.</param>
/// <param name="UpdatedAt">Time of the last change in UTC.</param>
/// <param name="Version">Version of the task.</param>
public sealed record TaskDto(
    Guid Id,
    string Title,
    string? Description,
    TaskItemStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Version)
{
    /// <summary>
    /// Copies a task.
    /// </summary>
    /// <param name="task">Task to copy.</param>
    /// <returns>The copy.</returns>
    internal static TaskDto From(TaskItem task) =>
        new(task.Id, task.Title, task.Description, task.Status, task.CreatedAt, task.UpdatedAt, task.Version);

    /// <summary>
    /// Returns the identifier only. The generated method of a record would reveal title and description in logs.
    /// </summary>
    /// <returns>Text without sensitive data.</returns>
    public override string ToString() => $"Task {Id}";
}
