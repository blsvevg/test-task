using System.ComponentModel.DataAnnotations;
using TaskManagement.Api.Validation;
using TaskManagement.Domain;

namespace TaskManagement.Api.Models;

/// <summary>
/// Content of a new task.
/// </summary>
public sealed record CreateTaskRequest
{
    /// <summary>Short name of the task. Surrounding whitespace is removed.</summary>
    /// <example>Prepare the monthly report</example>
    [Required]
    [StringLength(TaskItem.TitleMaxLength)]
    [NoNullCharacters]
    public string? Title { get; init; }

    /// <summary>Optional details.</summary>
    /// <example>Collect the figures and send a draft for review.</example>
    [StringLength(TaskItem.DescriptionMaxLength)]
    [NoNullCharacters]
    public string? Description { get; init; }

    /// <summary>Initial status. Defaults to <c>New</c>.</summary>
    /// <example>New</example>
    [EnumDataType(typeof(TaskItemStatus))]
    public TaskItemStatus Status { get; init; } = TaskItemStatus.New;

    /// <summary>
    /// Returns a fixed text, because the content is sensitive.
    /// </summary>
    /// <returns>Text without sensitive data.</returns>
    public override string ToString() => nameof(CreateTaskRequest);
}
