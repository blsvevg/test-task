using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskManagement.Contracts;

/// <summary>
/// The single definition of how events look as JSON, shared by senders and receivers.
/// </summary>
public static class TaskEventSerializer
{
    /// <summary>Serializer settings: camel case names, enumerations as text.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>
    /// Converts an event to JSON.
    /// </summary>
    /// <param name="taskEvent">Event to convert.</param>
    /// <returns>JSON text.</returns>
    public static string Serialize(TaskChangedEvent taskEvent) => JsonSerializer.Serialize(taskEvent, Options);

    /// <summary>
    /// Reads and validates an event.
    /// </summary>
    /// <param name="utf8Json">JSON in UTF-8.</param>
    /// <returns>The event, or <see langword="null"/> if the data is not a valid event.</returns>
    public static TaskChangedEvent? TryDeserialize(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            var taskEvent = JsonSerializer.Deserialize<TaskChangedEvent>(utf8Json, Options);
            return taskEvent?.IsValid() == true ? taskEvent : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
