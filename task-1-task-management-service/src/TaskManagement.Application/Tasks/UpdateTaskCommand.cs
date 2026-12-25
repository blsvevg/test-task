using TaskManagement.Domain;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Request to replace the editable fields of a task.
/// </summary>
/// <param name="Id">Task to change.</param>
/// <param name="Title">New title.</param>
/// <param name="Description">New description.</param>
/// <param name="Status">New status.</param>
/// <param name="ExpectedVersion">Version the caller has seen, or <see langword="null"/> to skip the check.</param>
public sealed record UpdateTaskCommand(Guid Id, string Title, string? Description, TaskItemStatus Status, int? ExpectedVersion)
{
    /// <summary>
    /// Returns the identifier only, because the content is sensitive.
    /// </summary>
    /// <returns>Text without sensitive data.</returns>
    public override string ToString() => $"{nameof(UpdateTaskCommand)} {Id}";
}
