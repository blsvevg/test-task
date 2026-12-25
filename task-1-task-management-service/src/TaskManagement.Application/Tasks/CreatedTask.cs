namespace TaskManagement.Application.Tasks;

/// <summary>
/// Result of a create request.
/// </summary>
/// <param name="Task">The task.</param>
/// <param name="IsReplay">Whether the task had already been created by an earlier request with the same key.</param>
public sealed record CreatedTask(TaskDto Task, bool IsReplay);
