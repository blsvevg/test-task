using System.Diagnostics.CodeAnalysis;

namespace TaskManagement.Application.Common;

/// <summary>
/// Outcome of a use case: either a value or an expected error.
/// </summary>
/// <typeparam name="T">Type of the value.</typeparam>
public sealed record OperationResult<T>
    where T : class
{
    private OperationResult(T? value, OperationError error)
    {
        Value = value;
        Error = error;
    }

    /// <summary>The value, if the operation succeeded.</summary>
    public T? Value { get; }

    /// <summary>The error, or <see cref="OperationError.None"/>.</summary>
    public OperationError Error { get; }

    /// <summary>Whether the operation succeeded.</summary>
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsSuccess => Error == OperationError.None;

    /// <summary>
    /// Creates a successful result.
    /// </summary>
    /// <param name="value">Value to return.</param>
    /// <returns>The result.</returns>
    internal static OperationResult<T> Success(T value) => new(value, OperationError.None);

    /// <summary>
    /// Creates a failed result.
    /// </summary>
    /// <param name="error">Reason of the failure.</param>
    /// <returns>The result.</returns>
    internal static OperationResult<T> Failure(OperationError error) => new(null, error);
}
