using TaskManagement.Domain;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Request to create a task.
/// </summary>
/// <param name="IdempotencyKey">Key chosen by the client; the same key never creates a second task.</param>
/// <param name="Title">Title.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Status">Initial status.</param>
public sealed record CreateTaskCommand(string IdempotencyKey, string Title, string? Description, TaskItemStatus Status)
{
    /// <summary>
    /// Returns a fixed text, because the content is sensitive.
    /// </summary>
    /// <returns>Text without sensitive data.</returns>
    public override string ToString() => nameof(CreateTaskCommand);
}
