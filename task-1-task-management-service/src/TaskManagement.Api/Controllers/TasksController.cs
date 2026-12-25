using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using TaskManagement.Api.Models;
using TaskManagement.Api.Validation;
using TaskManagement.Application.Common;
using TaskManagement.Application.Tasks;

namespace TaskManagement.Api.Controllers;

/// <summary>
/// Creates, reads, changes and deletes tasks.
/// </summary>
/// <param name="taskService">Use cases.</param>
[ApiController]
[Route("api/v1/tasks")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, MediaTypeNames.Application.ProblemJson)]
public sealed class TasksController(ITaskService taskService) : ControllerBase
{
    /// <summary>Request header that makes a create request safe to repeat.</summary>
    internal const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <summary>Response header that marks the answer to a repeated create request.</summary>
    internal const string IdempotencyReplayedHeader = "Idempotency-Replayed";

    private const string IfMatchHeader = "If-Match";

    /// <summary>
    /// Creates a task.
    /// </summary>
    /// <remarks>
    /// Send a new unique key with every new task, for example a UUID. If you get no answer, repeat the request with
    /// the same key: the existing task is returned and no second one is created. Keys are remembered for 7 days.
    /// </remarks>
    /// <param name="idempotencyKey">Unique key of this task, 16 to 128 visible ASCII characters.</param>
    /// <param name="request">Content of the task.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new task, or the existing one for a repeated request.</returns>
    /// <response code="201">The task was created, or had been created by an earlier request with the same key.</response>
    /// <response code="400">The content or the key is missing or invalid.</response>
    /// <response code="410">The task created with this key has been deleted since.</response>
    /// <response code="422">The key was already used with different content.</response>
    [HttpPost]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status410Gone, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<TaskResponse>> CreateAsync(
        [FromHeader(Name = IdempotencyKeyHeader), Required, IdempotencyKey] string idempotencyKey,
        [FromBody] CreateTaskRequest request,
        CancellationToken cancellationToken)
    {
        // Validation has already rejected a missing title.
        var command = new CreateTaskCommand(idempotencyKey, request.Title!, request.Description, request.Status);
        var result = await taskService.CreateAsync(command, cancellationToken);
        if (!result.IsSuccess)
        {
            return ToProblem(result.Error);
        }

        if (result.Value.IsReplay)
        {
            Response.Headers[IdempotencyReplayedHeader] = "true";
        }

        SetETag(result.Value.Task);
        return CreatedAtRoute(nameof(GetAsync), new { id = result.Value.Task.Id }, TaskResponse.From(result.Value.Task));
    }

    /// <summary>
    /// Gets a task.
    /// </summary>
    /// <param name="id">Identifier of the task.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The task.</returns>
    /// <response code="200">The task.</response>
    /// <response code="404">The task does not exist.</response>
    [HttpGet("{id:guid}", Name = nameof(GetAsync))]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<TaskResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await taskService.GetAsync(id, cancellationToken);
        return ToResponse(result);
    }

    /// <summary>
    /// Gets a list of tasks, newest first.
    /// </summary>
    /// <param name="request">Filter and page.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One page of tasks.</returns>
    /// <response code="200">The page. It is empty if there are no more tasks.</response>
    /// <response code="400">The filter or page is invalid.</response>
    [HttpGet]
    [ProducesResponseType<TaskListResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<TaskListResponse>> ListAsync([FromQuery] ListTasksRequest request, CancellationToken cancellationToken)
    {
        var page = await taskService.ListAsync(new ListTasksQuery(request.Status, request.Page, request.PageSize), cancellationToken);
        return TaskListResponse.From(page);
    }

    /// <summary>
    /// Replaces title, description and status of a task.
    /// </summary>
    /// <remarks>
    /// Send the <c>ETag</c> of the version you have seen in the <c>If-Match</c> header to avoid overwriting changes
    /// made by someone else. If nothing differs, the version stays the same and no event is sent.
    /// </remarks>
    /// <param name="id">Identifier of the task.</param>
    /// <param name="request">New content.</param>
    /// <param name="ifMatch">Optional version, for example <c>"3"</c> including the quotes.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The task after the change.</returns>
    /// <response code="200">The task after the change.</response>
    /// <response code="400">The content or the version is invalid.</response>
    /// <response code="404">The task does not exist.</response>
    /// <response code="409">Someone else changed the task at the same moment. Load it and try again.</response>
    /// <response code="412">The task has a newer version than the one in <c>If-Match</c>.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<TaskResponse>> UpdateAsync(
        Guid id,
        [FromBody] UpdateTaskRequest request,
        [FromHeader(Name = IfMatchHeader)] string? ifMatch,
        CancellationToken cancellationToken)
    {
        if (!TryParseVersion(ifMatch, out var expectedVersion))
        {
            return InvalidIfMatch();
        }

        // Validation has already rejected a missing title or status.
        var command = new UpdateTaskCommand(id, request.Title!, request.Description, request.Status!.Value, expectedVersion);
        var result = await taskService.UpdateAsync(command, cancellationToken);
        return ToResponse(result);
    }

    /// <summary>
    /// Permanently deletes a task.
    /// </summary>
    /// <param name="id">Identifier of the task.</param>
    /// <param name="ifMatch">Optional version, for example <c>"3"</c> including the quotes.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>No content.</returns>
    /// <response code="204">The task was deleted.</response>
    /// <response code="400">The version is invalid.</response>
    /// <response code="404">The task does not exist.</response>
    /// <response code="409">Someone else changed the task at the same moment.</response>
    /// <response code="412">The task has a newer version than the one in <c>If-Match</c>.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult> DeleteAsync(
        Guid id,
        [FromHeader(Name = IfMatchHeader)] string? ifMatch,
        CancellationToken cancellationToken)
    {
        if (!TryParseVersion(ifMatch, out var expectedVersion))
        {
            return InvalidIfMatch();
        }

        var error = await taskService.DeleteAsync(id, expectedVersion, cancellationToken);
        return error == OperationError.None ? NoContent() : ToProblem(error);
    }

    /// <summary>
    /// Reads the version from an <c>If-Match</c> header.
    /// </summary>
    /// <param name="ifMatch">Header value; missing or <c>*</c> means any version.</param>
    /// <param name="version">The version, or <see langword="null"/> for any.</param>
    /// <returns>Whether the header is valid.</returns>
    private static bool TryParseVersion(string? ifMatch, out int? version)
    {
        version = null;
        if (string.IsNullOrEmpty(ifMatch) || ifMatch == "*")
        {
            return true;
        }

        if (ifMatch is ['"', .. var digits, '"']
            && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
        {
            version = parsed;
            return true;
        }

        return false;
    }

    private ActionResult InvalidIfMatch()
    {
        ModelState.AddModelError(IfMatchHeader, "The header must contain one version in quotes, as sent in the ETag header.");
        return ValidationProblem(ModelState);
    }

    private ActionResult<TaskResponse> ToResponse(OperationResult<TaskDto> result)
    {
        if (!result.IsSuccess)
        {
            return ToProblem(result.Error);
        }

        SetETag(result.Value);
        return TaskResponse.From(result.Value);
    }

    private void SetETag(TaskDto task) =>
        Response.Headers.ETag = string.Create(CultureInfo.InvariantCulture, $"\"{task.Version}\"");

    private ObjectResult ToProblem(OperationError error)
    {
        var (status, detail) = error switch
        {
            OperationError.NotFound =>
                (StatusCodes.Status404NotFound, "The task does not exist."),
            OperationError.VersionMismatch =>
                (StatusCodes.Status412PreconditionFailed, "The task has changed since the version in If-Match."),
            OperationError.ConcurrentChange =>
                (StatusCodes.Status409Conflict, "Someone else changed the task at the same moment. Load it and try again."),
            OperationError.IdempotencyKeyReused =>
                (StatusCodes.Status422UnprocessableEntity, "The idempotency key was already used with different content."),
            OperationError.AlreadyDeleted =>
                (StatusCodes.Status410Gone, "The task created with this idempotency key has been deleted."),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, "Unknown error."),
        };
        return Problem(detail, statusCode: status);
    }
}
