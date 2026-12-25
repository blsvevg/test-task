using System.ComponentModel.DataAnnotations;

namespace TaskManagement.Infrastructure.Messaging;

/// <summary>
/// Connection to RabbitMQ, section <c>RabbitMq</c>.
/// </summary>
internal sealed class RabbitMqOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "RabbitMq";

    /// <summary>Host name of the broker.</summary>
    [Required]
    public string HostName { get; init; } = string.Empty;

    /// <summary>Port of the broker.</summary>
    [Range(1, 65535)]
    public int Port { get; init; } = 5672;

    /// <summary>Virtual host.</summary>
    [Required]
    public string VirtualHost { get; init; } = "/";

    /// <summary>User name.</summary>
    [Required]
    public string UserName { get; init; } = string.Empty;

    /// <summary>Password.</summary>
    [Required]
    public string Password { get; init; } = string.Empty;

    /// <summary>How long to wait for the broker to confirm an event.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:01:00")]
    public TimeSpan PublishTimeout { get; init; } = TimeSpan.FromSeconds(5);
}
