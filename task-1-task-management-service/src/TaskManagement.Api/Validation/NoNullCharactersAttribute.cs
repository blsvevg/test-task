using System.ComponentModel.DataAnnotations;

namespace TaskManagement.Api.Validation;

/// <summary>
/// Rejects text with the character U+0000, which PostgreSQL cannot store.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NoNullCharactersAttribute : ValidationAttribute
{
    /// <summary>
    /// Creates the attribute.
    /// </summary>
    public NoNullCharactersAttribute()
        : base("The field {0} must not contain null characters.")
    {
    }

    /// <inheritdoc />
    public override bool IsValid(object? value) =>
        value is not string text || !text.Contains('\0', StringComparison.Ordinal);
}
