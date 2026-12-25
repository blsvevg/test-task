using System.ComponentModel.DataAnnotations;

namespace TaskManagement.Api.Validation;

/// <summary>
/// Checks the form of an idempotency key: 16 to 128 visible ASCII characters. Use together with
/// <see cref="RequiredAttribute"/>.
/// </summary>
/// <remarks>
/// The minimum length keeps clients from using simple counters, which would collide with keys of other clients.
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class IdempotencyKeyAttribute : ValidationAttribute
{
    private const int MinLength = 16;
    private const int MaxLength = 128;

    /// <summary>
    /// Creates the attribute.
    /// </summary>
    public IdempotencyKeyAttribute()
        : base($"The header must contain {MinLength} to {MaxLength} visible ASCII characters without spaces, for example a UUID.")
    {
    }

    /// <inheritdoc />
    public override bool IsValid(object? value) =>
        value is null
        || (value is string { Length: >= MinLength and <= MaxLength } key && key.All(character => character is > ' ' and <= '~'));
}
