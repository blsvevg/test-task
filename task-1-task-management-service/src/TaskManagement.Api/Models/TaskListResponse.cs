using TaskManagement.Application.Common;
using TaskManagement.Application.Tasks;

namespace TaskManagement.Api.Models;

/// <summary>
/// One page of tasks, newest first.
/// </summary>
public sealed record TaskListResponse
{
    /// <summary>Tasks on this page.</summary>
    public required IReadOnlyList<TaskResponse> Items { get; init; }

    /// <summary>Page number, starting at 1.</summary>
    public required int Page { get; init; }

    /// <summary>Tasks per page.</summary>
    public required int PageSize { get; init; }

    /// <summary>Number of matching tasks on all pages.</summary>
    public required long TotalCount { get; init; }

    /// <summary>
    /// Creates a response.
    /// </summary>
    /// <param name="page">Page to show.</param>
    /// <returns>The response.</returns>
    internal static TaskListResponse From(PagedResult<TaskDto> page) => new()
    {
        Items = [.. page.Items.Select(TaskResponse.From)],
        Page = page.Page,
        PageSize = page.PageSize,
        TotalCount = page.TotalCount,
    };
}
