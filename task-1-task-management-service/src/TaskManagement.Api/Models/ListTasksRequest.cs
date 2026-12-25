using System.ComponentModel.DataAnnotations;
using TaskManagement.Domain;

namespace TaskManagement.Api.Models;

/// <summary>
/// Filter and page of a task list.
/// </summary>
public sealed record ListTasksRequest
{
    /// <summary>Largest allowed page size.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Only tasks with this status. Leave out to get all.</summary>
    [EnumDataType(typeof(TaskItemStatus))]
    public TaskItemStatus? Status { get; init; }

    /// <summary>Page number, starting at 1.</summary>
    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;

    /// <summary>Tasks per page, at most 100.</summary>
    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;
}
