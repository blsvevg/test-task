namespace TaskManagement.Application.Persistence;

/// <summary>
/// Calculates growing delays between attempts: 1, 2, 4, 8 seconds and so on.
/// </summary>
internal static class ExponentialBackoff
{
    private const int MaxExponent = 20;

    /// <summary>
    /// Gets the delay before the next attempt.
    /// </summary>
    /// <param name="failedAttempts">Number of failures so far, at least 1.</param>
    /// <param name="maxDelay">Longest allowed delay.</param>
    /// <returns>The delay.</returns>
    public static TimeSpan GetDelay(int failedAttempts, TimeSpan maxDelay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempts, 1);
        var delay = TimeSpan.FromSeconds(Math.Pow(2, Math.Min(failedAttempts - 1, MaxExponent)));
        return delay < maxDelay ? delay : maxDelay;
    }
}
