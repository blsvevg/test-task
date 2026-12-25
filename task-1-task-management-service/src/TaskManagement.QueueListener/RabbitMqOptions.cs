using System.ComponentModel.DataAnnotations;

namespace TaskManagement.QueueListener;

/// <summary>
/// Connection to RabbitMQ and names of the queues, section <c>RabbitMq</c>.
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

    /// <summary>Queue with the events for this service.</summary>
    [Required]
    public string QueueName { get; init; } = "task-events.logger";

    /// <summary>Pause before connecting again after an error.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:05:00")]
    public TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Exchange that receives events that cannot be processed.</summary>
    public string DeadLetterExchangeName => $"{QueueName}.dlx";

    /// <summary>Queue that keeps events that cannot be processed, for inspection.</summary>
    public string DeadLetterQueueName => $"{QueueName}.dlq";
}
