using System.ComponentModel.DataAnnotations;
using TaskManagement.Api.Validation;
using TaskManagement.Domain;

namespace TaskManagement.Api.Models;

/// <summary>
/// Complete new content of a task. Fields that are left out are not kept: a missing description is removed.
/// </summary>
public sealed record UpdateTaskRequest
{
    /// <summary>Short name of the task. Surrounding whitespace is removed.</summary>
    /// <example>Prepare the monthly report</example>
    [Required]
    [StringLength(TaskItem.TitleMaxLength)]
    [NoNullCharacters]
    public string? Title { get; init; }

    /// <summary>Optional details.</summary>
    /// <example>Draft sent; waiting for comments.</example>
    [StringLength(TaskItem.DescriptionMaxLength)]
    [NoNullCharacters]
    public string? Description { get; init; }

    /// <summary>New status. Any change is allowed.</summary>
    /// <example>InProgress</example>
    [Required]
    [EnumDataType(typeof(TaskItemStatus))]
    public TaskItemStatus? Status { get; init; }

    /// <summary>
    /// Returns a fixed text, because the content is sensitive.
    /// </summary>
    /// <returns>Text without sensitive data.</returns>
    public override string ToString() => nameof(UpdateTaskRequest);
}
