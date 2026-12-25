using TaskManagement.Application.Common;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Use cases for managing tasks.
/// </summary>
public interface ITaskService
{
    /// <summary>
    /// Creates a task, or returns the existing one if the request is a retry.
    /// </summary>
    /// <param name="command">Content of the task and the idempotency key.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>
    /// The task, or <see cref="OperationError.IdempotencyKeyReused"/> or <see cref="OperationError.AlreadyDeleted"/>.
    /// </returns>
    Task<OperationResult<CreatedTask>> CreateAsync(CreateTaskCommand command, CancellationToken cancellationToken);

    /// <summary>
    /// Gets a task.
    /// </summary>
    /// <param name="id">Identifier of the task.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The task, or <see cref="OperationError.NotFound"/>.</returns>
    Task<OperationResult<TaskDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Gets one page of tasks, newest first.
    /// </summary>
    /// <param name="query">Filter and page.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The page.</returns>
    Task<PagedResult<TaskDto>> ListAsync(ListTasksQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the editable fields of a task.
    /// </summary>
    /// <param name="command">New content.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>
    /// The updated task, or <see cref="OperationError.NotFound"/>, <see cref="OperationError.VersionMismatch"/> or
    /// <see cref="OperationError.ConcurrentChange"/>.
    /// </returns>
    Task<OperationResult<TaskDto>> UpdateAsync(UpdateTaskCommand command, CancellationToken cancellationToken);

    /// <summary>
    /// Permanently deletes a task.
    /// </summary>
    /// <param name="id">Identifier of the task.</param>
    /// <param name="expectedVersion">Version the caller has seen, or <see langword="null"/> to skip the check.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>
    /// <see cref="OperationError.None"/>, <see cref="OperationError.NotFound"/>,
    /// <see cref="OperationError.VersionMismatch"/> or <see cref="OperationError.ConcurrentChange"/>.
    /// </returns>
    Task<OperationError> DeleteAsync(Guid id, int? expectedVersion, CancellationToken cancellationToken);
}
