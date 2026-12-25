using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using TaskManagement.Contracts;

namespace TaskManagement.SyncListener.Controllers;

/// <summary>
/// Receives task events over HTTP and logs them.
/// </summary>
/// <param name="logger">Logger.</param>
[ApiController]
[Route(TaskEventRouting.HttpEndpointPath)]
public sealed partial class TaskEventsController(ILogger<TaskEventsController> logger) : ControllerBase
{
    /// <summary>
    /// Receives one event. Receiving the same event again is harmless.
    /// </summary>
    /// <param name="taskEvent">Event to log.</param>
    /// <returns>No content.</returns>
    /// <response code="204">The event was logged.</response>
    /// <response code="400">The event is invalid.</response>
    [HttpPost]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public ActionResult Receive([FromBody] TaskChangedEvent taskEvent)
    {
        ArgumentNullException.ThrowIfNull(taskEvent);
        if (!taskEvent.IsValid())
        {
            ModelState.AddModelError(string.Empty, "The event is not valid.");
            return ValidationProblem(ModelState);
        }

        LogEventReceived(
            logger,
            taskEvent.ChangeType,
            taskEvent.TaskId,
            taskEvent.Version,
            taskEvent.Status,
            string.Join(',', taskEvent.ChangedFields),
            taskEvent.OccurredAt,
            taskEvent.EventId);
        return NoContent();
    }

    [LoggerMessage(EventId = 4000, Level = LogLevel.Information, Message = "Received over HTTP: task {TaskId} {ChangeType}, version {TaskVersion}, status {TaskStatus}, changed fields [{ChangedFields}], occurred at {OccurredAt:O}, event {TaskEventId}")]
    private static partial void LogEventReceived(
        ILogger logger,
        TaskChangeType changeType,
        Guid taskId,
        int taskVersion,
        TaskEventStatus taskStatus,
        string changedFields,
        DateTimeOffset occurredAt,
        Guid taskEventId);
}
