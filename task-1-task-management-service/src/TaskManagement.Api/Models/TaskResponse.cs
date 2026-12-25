using TaskManagement.Application.Tasks;
using TaskManagement.Domain;

namespace TaskManagement.Api.Models;

/// <summary>
/// A task.
/// </summary>
public sealed record TaskResponse
{
    /// <summary>Unique identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Short name of the task.</summary>
    public required string Title { get; init; }

    /// <summary>Optional details.</summary>
    public string? Description { get; init; }

    /// <summary>Current status.</summary>
    public required TaskItemStatus Status { get; init; }

    /// <summary>Creation time in UTC.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Time of the last change in UTC.</summary>
    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Version of the task. The same number is sent in the <c>ETag</c> header.</summary>
    public required int Version { get; init; }

    /// <summary>
    /// Creates a response.
    /// </summary>
    /// <param name="task">Task to show.</param>
    /// <returns>The response.</returns>
    internal static TaskResponse From(TaskDto task) => new()
    {
        Id = task.Id,
        Title = task.Title,
        Description = task.Description,
        Status = task.Status,
        CreatedAt = task.CreatedAt,
        UpdatedAt = task.UpdatedAt,
        Version = task.Version,
    };

    /// <summary>
    /// Returns the identifier only, because the content is sensitive.
    /// </summary>
    /// <returns>Text without sensitive data.</returns>
    public override string ToString() => $"Task {Id}";
}
