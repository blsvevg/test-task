using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using TaskManagement.Application.Abstractions;
using TaskManagement.Contracts;

namespace TaskManagement.Infrastructure.Notifications;

/// <summary>
/// Notifies the synchronous listener over HTTP. Time limit, retry and circuit breaker are part of the HTTP client.
/// </summary>
/// <param name="httpClient">Client configured for the listener.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class HttpTaskChangeNotifier(HttpClient httpClient, ILogger<HttpTaskChangeNotifier> logger)
    : ITaskChangeNotifier
{
    /// <inheritdoc />
    public async Task NotifyAsync(TaskChangedEvent taskEvent)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                TaskEventRouting.HttpEndpointPath,
                taskEvent,
                TaskEventSerializer.Options,
                CancellationToken.None);

            if (!response.IsSuccessStatusCode)
            {
                LogRejected(logger, taskEvent.EventId, taskEvent.TaskId, (int)response.StatusCode);
            }
        }
        catch (Exception exception)
        {
            // Whatever went wrong, the change is saved and the queue delivers the event as well.
            LogUnreachable(logger, taskEvent.EventId, taskEvent.TaskId, exception.GetType().Name);
        }
    }

    [LoggerMessage(EventId = 3000, Level = LogLevel.Warning, Message = "Synchronous listener rejected event {TaskEventId} for task {TaskId} with status {StatusCode}")]
    private static partial void LogRejected(ILogger logger, Guid taskEventId, Guid taskId, int statusCode);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Warning, Message = "Synchronous listener did not receive event {TaskEventId} for task {TaskId}: {ErrorType}")]
    private static partial void LogUnreachable(ILogger logger, Guid taskEventId, Guid taskId, string errorType);
}
