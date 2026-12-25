using System.ComponentModel.DataAnnotations;

namespace TaskManagement.Infrastructure.Notifications;

/// <summary>
/// Connection to the synchronous listener, section <c>SyncListener</c>.
/// </summary>
internal sealed class SyncListenerOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "SyncListener";

    /// <summary>Base address of the listener.</summary>
    [Required]
    public Uri? BaseUrl { get; init; }

    /// <summary>Longest time a user request may wait for the listener, including the retry.</summary>
    [Range(typeof(TimeSpan), "00:00:00.200", "00:00:30")]
    public TimeSpan TotalTimeout { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Longest time for a single attempt.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:00:30")]
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromMilliseconds(900);
}
