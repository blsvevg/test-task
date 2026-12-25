using TaskManagement.Domain;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Request for one page of tasks.
/// </summary>
/// <param name="Status">Only tasks with this status, or all if <see langword="null"/>.</param>
/// <param name="Page">Page number, starting at 1.</param>
/// <param name="PageSize">Number of tasks per page.</param>
public sealed record ListTasksQuery(TaskItemStatus? Status, int Page, int PageSize);
