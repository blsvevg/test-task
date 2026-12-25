using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Application.Persistence;
using TaskManagement.Contracts;
using TaskManagement.Domain;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Default implementation of <see cref="ITaskService"/>.
/// </summary>
/// <remarks>
/// Every change is saved with a single <c>SaveChangesAsync</c> call, which is one transaction: the task, its event and
/// the record of the request are stored together or not at all.
/// </remarks>
/// <param name="dbContext">Database.</param>
/// <param name="notifier">Synchronous listener.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
internal sealed partial class TaskService(
    TaskManagementDbContext dbContext,
    ITaskChangeNotifier notifier,
    TimeProvider timeProvider,
    ILogger<TaskService> logger) : ITaskService
{
    /// <inheritdoc />
    public async Task<OperationResult<CreatedTask>> CreateAsync(CreateTaskCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var keyHash = IdempotencyHasher.HashKey(command.IdempotencyKey);
        var requestHash = IdempotencyHasher.HashContent(command);

        var earlier = await FindEarlierRequestAsync(keyHash, cancellationToken);
        if (earlier is not null)
        {
            return await ReplayAsync(earlier, requestHash, cancellationToken);
        }

        var task = TaskItem.Create(command.Title, command.Description, command.Status, timeProvider.GetUtcNow());
        var taskEvent = TaskChangedEventFactory.Created(task);
        dbContext.Tasks.Add(task);
        dbContext.OutboxMessages.Add(OutboxMessage.From(taskEvent));
        dbContext.IdempotencyRecords.Add(new IdempotencyRecord
        {
            KeyHash = keyHash,
            RequestHash = requestHash,
            TaskId = task.Id,
            CreatedAt = task.CreatedAt,
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DatabaseErrors.IsDuplicateIdempotencyKey(exception))
        {
            // Another request with the same key won the race. The database made us wait until it was committed.
            dbContext.ChangeTracker.Clear();
            earlier = await FindEarlierRequestAsync(keyHash, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency record disappeared after a duplicate was reported.");
            return await ReplayAsync(earlier, requestHash, cancellationToken);
        }

        await ReportAsync(taskEvent);
        return OperationResult<CreatedTask>.Success(new CreatedTask(TaskDto.From(task), IsReplay: false));
    }

    /// <inheritdoc />
    public async Task<OperationResult<TaskDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await dbContext.Tasks.AsNoTracking().FirstOrDefaultAsync(task => task.Id == id, cancellationToken);
        return task is null
            ? OperationResult<TaskDto>.Failure(OperationError.NotFound)
            : OperationResult<TaskDto>.Success(TaskDto.From(task));
    }

    /// <inheritdoc />
    public async Task<PagedResult<TaskDto>> ListAsync(ListTasksQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.PageSize, 1);

        var tasks = dbContext.Tasks.AsNoTracking();
        if (query.Status is { } status)
        {
            tasks = tasks.Where(task => task.Status == status);
        }

        var total = await tasks.LongCountAsync(cancellationToken);
        var items = await tasks
            .OrderByDescending(task => task.CreatedAt)
            .ThenByDescending(task => task.Id)
            .Skip(checked((query.Page - 1) * query.PageSize))
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<TaskDto>([.. items.Select(TaskDto.From)], query.Page, query.PageSize, total);
    }

    /// <inheritdoc />
    public async Task<OperationResult<TaskDto>> UpdateAsync(UpdateTaskCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var task = await dbContext.Tasks.FirstOrDefaultAsync(task => task.Id == command.Id, cancellationToken);
        if (task is null)
        {
            return OperationResult<TaskDto>.Failure(OperationError.NotFound);
        }

        if (command.ExpectedVersion is { } expected && expected != task.Version)
        {
            return OperationResult<TaskDto>.Failure(OperationError.VersionMismatch);
        }

        var changedFields = task.Update(command.Title, command.Description, command.Status, timeProvider.GetUtcNow());
        if (changedFields.Count == 0)
        {
            return OperationResult<TaskDto>.Success(TaskDto.From(task));
        }

        var taskEvent = TaskChangedEventFactory.Updated(task, changedFields);
        dbContext.OutboxMessages.Add(OutboxMessage.From(taskEvent));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DatabaseErrors.IsConcurrentChange(exception))
        {
            return OperationResult<TaskDto>.Failure(OperationError.ConcurrentChange);
        }

        await ReportAsync(taskEvent);
        return OperationResult<TaskDto>.Success(TaskDto.From(task));
    }

    /// <inheritdoc />
    public async Task<OperationError> DeleteAsync(Guid id, int? expectedVersion, CancellationToken cancellationToken)
    {
        var task = await dbContext.Tasks.FirstOrDefaultAsync(task => task.Id == id, cancellationToken);
        if (task is null)
        {
            return OperationError.NotFound;
        }

        if (expectedVersion is { } expected && expected != task.Version)
        {
            return OperationError.VersionMismatch;
        }

        var taskEvent = TaskChangedEventFactory.Deleted(task, timeProvider.GetUtcNow());
        dbContext.Tasks.Remove(task);
        dbContext.OutboxMessages.Add(OutboxMessage.From(taskEvent));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DatabaseErrors.IsConcurrentChange(exception))
        {
            return OperationError.ConcurrentChange;
        }

        await ReportAsync(taskEvent);
        return OperationError.None;
    }

    private Task<IdempotencyRecord?> FindEarlierRequestAsync(string keyHash, CancellationToken cancellationToken) =>
        dbContext.IdempotencyRecords.AsNoTracking().FirstOrDefaultAsync(record => record.KeyHash == keyHash, cancellationToken);

    private async Task<OperationResult<CreatedTask>> ReplayAsync(
        IdempotencyRecord earlier,
        string requestHash,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(earlier.RequestHash, requestHash, StringComparison.Ordinal))
        {
            return OperationResult<CreatedTask>.Failure(OperationError.IdempotencyKeyReused);
        }

        var task = await dbContext.Tasks.AsNoTracking().FirstOrDefaultAsync(task => task.Id == earlier.TaskId, cancellationToken);
        if (task is null)
        {
            return OperationResult<CreatedTask>.Failure(OperationError.AlreadyDeleted);
        }

        LogCreateReplayed(logger, task.Id);
        return OperationResult<CreatedTask>.Success(new CreatedTask(TaskDto.From(task), IsReplay: true));
    }

    private async Task ReportAsync(TaskChangedEvent taskEvent)
    {
        LogTaskChanged(logger, taskEvent.ChangeType, taskEvent.TaskId, taskEvent.Version, taskEvent.EventId);
        await notifier.NotifyAsync(taskEvent);
    }

    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "Task {TaskId} saved: {ChangeType}, version {TaskVersion}, event {TaskEventId}")]
    private static partial void LogTaskChanged(ILogger logger, TaskChangeType changeType, Guid taskId, int taskVersion, Guid taskEventId);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Create request repeated; returning existing task {TaskId}")]
    private static partial void LogCreateReplayed(ILogger logger, Guid taskId);
}
