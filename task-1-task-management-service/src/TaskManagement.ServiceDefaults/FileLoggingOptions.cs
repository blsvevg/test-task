using System.ComponentModel.DataAnnotations;

namespace TaskManagement.ServiceDefaults;

/// <summary>
/// Settings of the optional log files, section <c>FileLogging</c>.
/// </summary>
public sealed class FileLoggingOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "FileLogging";

    /// <summary>Whether log files are written in addition to the console. Off by default.</summary>
    public bool Enabled { get; init; }

    /// <summary>Folder for the files.</summary>
    [Required]
    public string Directory { get; init; } = "logs";

    /// <summary>Size at which a new file is started.</summary>
    [Range(1024, 1024L * 1024 * 1024)]
    public long FileSizeLimitBytes { get; init; } = 20L * 1024 * 1024;

    /// <summary>Number of files kept per instance; older ones are deleted.</summary>
    [Range(1, 1000)]
    public int RetainedFileCount { get; init; } = 10;
}
