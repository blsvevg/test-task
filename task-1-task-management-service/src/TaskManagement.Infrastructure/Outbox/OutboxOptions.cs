using System.ComponentModel.DataAnnotations;

namespace TaskManagement.Infrastructure.Outbox;

/// <summary>
/// Settings of the outbox, section <c>Outbox</c>.
/// </summary>
internal sealed class OutboxOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "Outbox";

    /// <summary>Pause between two checks when there is nothing to publish.</summary>
    [Range(typeof(TimeSpan), "00:00:00.050", "00:05:00")]
    public TimeSpan PollingInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Maximum number of events published in one transaction.</summary>
    [Range(1, 1000)]
    public int BatchSize { get; init; } = 50;

    /// <summary>Longest pause between two attempts.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>How long published events and idempotency records are kept.</summary>
    [Range(typeof(TimeSpan), "01:00:00", "365.00:00:00")]
    public TimeSpan RetentionPeriod { get; init; } = TimeSpan.FromDays(7);

    /// <summary>Pause between two purges.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "1.00:00:00")]
    public TimeSpan CleanupInterval { get; init; } = TimeSpan.FromHours(1);
}
