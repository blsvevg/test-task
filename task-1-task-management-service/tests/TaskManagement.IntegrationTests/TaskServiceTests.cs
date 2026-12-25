using AutoFixture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Application.Persistence;
using TaskManagement.Application.Tasks;
using TaskManagement.Contracts;
using TaskManagement.Domain;
using TaskManagement.IntegrationTests.Infrastructure;

namespace TaskManagement.IntegrationTests;

/// <summary>
/// The use cases with a real database and a simulated synchronous listener.
/// </summary>
[TestClass]
public sealed class TaskServiceTests
{
    private readonly Fixture _fixture = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
    private readonly Mock<ITaskChangeNotifier> _notifier = new();
    private readonly List<TaskChangedEvent> _notified = [];
    private readonly List<TaskChangedEvent> _storedWhenNotified = [];
    private readonly List<TaskManagementDbContext> _contexts = [];
    private string _connectionString = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _connectionString = await Containers.CreateDatabaseAsync();
        _notifier.Setup(notifier => notifier.NotifyAsync(It.IsAny<TaskChangedEvent>()))
            .Returns(async (TaskChangedEvent taskEvent) =>
            {
                // Uses another connection, which sees committed data only.
                _storedWhenNotified.AddRange((await GetStoredEventsAsync()).Where(stored => stored.EventId == taskEvent.EventId));
                _notified.Add(taskEvent);
            });
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        foreach (var context in _contexts)
        {
            await context.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task Create_NewKey_StoresTaskAndEventTogetherThenNotifies()
    {
        // arrange
        var command = NewCreateCommand();

        // act
        var result = await CreateService().CreateAsync(command, CancellationToken.None);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.IsReplay.Should().BeFalse();
        await using var db = Containers.CreateDbContext(_connectionString);
        var task = await db.Tasks.SingleAsync();
        task.Id.Should().Be(result.Value.Task.Id);
        task.Title.Should().Be(command.Title);
        (await db.IdempotencyRecords.SingleAsync()).TaskId.Should().Be(task.Id);
        var stored = await GetStoredEventsAsync();
        stored.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            TaskId = task.Id,
            ChangeType = TaskChangeType.Created,
            Status = TaskEventStatus.New,
            Version = 1,
            OccurredAt = _clock.GetUtcNow(),
        });
        _notified.Should().BeEquivalentTo(stored);
        _storedWhenNotified.Should().BeEquivalentTo(stored, "the change must be committed before the listener hears about it");
    }

    [TestMethod]
    public async Task Create_EventNeverContainsTaskText()
    {
        // arrange
        var command = NewCreateCommand();

        // act
        await CreateService().CreateAsync(command, CancellationToken.None);

        // assert
        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.OutboxMessages.SingleAsync()).Payload.Should().NotContainAny(command.Title, command.Description, command.IdempotencyKey);
    }

    [TestMethod]
    public async Task Create_RepeatedRequest_ReturnsExistingTaskWithoutEvent()
    {
        // arrange
        var command = NewCreateCommand();
        var existing = await CreateTaskAsync(command);

        // act
        var result = await CreateService().CreateAsync(command, CancellationToken.None);

        // assert
        result.Value!.IsReplay.Should().BeTrue();
        result.Value.Task.Should().BeEquivalentTo(existing);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created);
    }

    [TestMethod]
    public async Task Create_SameKeyDifferentContent_IsRejected()
    {
        // arrange
        var command = NewCreateCommand();
        await CreateTaskAsync(command);

        // act
        var result = await CreateService().CreateAsync(command with { Title = "other" }, CancellationToken.None);

        // assert
        result.Error.Should().Be(OperationError.IdempotencyKeyReused);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created);
    }

    [TestMethod]
    public async Task Create_RepeatedAfterDeletion_ReportsDeletion()
    {
        // arrange
        var command = NewCreateCommand();
        var task = await CreateTaskAsync(command);
        await CreateService().DeleteAsync(task.Id, expectedVersion: null, CancellationToken.None);

        // act
        var result = await CreateService().CreateAsync(command, CancellationToken.None);

        // assert
        result.Error.Should().Be(OperationError.AlreadyDeleted);
    }

    [TestMethod]
    public async Task Create_LosesRaceAgainstSameKey_ReturnsTaskOfWinner()
    {
        // arrange
        var command = NewCreateCommand();
        TaskDto? winner = null;
        var loser = CreateService(beforeSave: async () => winner = await CreateTaskAsync(command));

        // act
        var result = await loser.CreateAsync(command, CancellationToken.None);

        // assert
        result.Value!.IsReplay.Should().BeTrue();
        result.Value.Task.Should().BeEquivalentTo(winner);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created);
        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.Tasks.CountAsync()).Should().Be(1);
    }

    [TestMethod]
    public async Task Create_SaveThrows_DoesNotNotify()
    {
        // arrange
        var service = CreateService(beforeSave: () => throw new TimeoutException());

        // act
        var act = () => service.CreateAsync(NewCreateCommand(), CancellationToken.None);

        // assert
        await act.Should().ThrowAsync<TimeoutException>();
        await ShouldHaveStoredAndSentAsync();
    }

    [TestMethod]
    public async Task Get_UnknownTask_ReturnsNotFound()
    {
        // act
        var result = await CreateService().GetAsync(Guid.NewGuid(), CancellationToken.None);

        // assert
        result.Error.Should().Be(OperationError.NotFound);
    }

    [TestMethod]
    public async Task List_ReturnsRequestedPageAndTotalOfFilter()
    {
        // arrange
        var oldest = await CreateTaskAsync();
        for (var number = 2; number <= 5; number++)
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            await CreateTaskAsync();
        }

        await CreateTaskAsync(NewCreateCommand() with { Status = TaskItemStatus.Completed });

        // act
        var page = await CreateService().ListAsync(new ListTasksQuery(TaskItemStatus.New, Page: 3, PageSize: 2), CancellationToken.None);

        // assert
        page.Items.Should().ContainSingle().Which.Id.Should().Be(oldest.Id);
        page.TotalCount.Should().Be(5);
    }

    [TestMethod]
    public async Task Update_Change_StoresEventWithChangedFieldNames()
    {
        // arrange
        var task = await CreateTaskAsync();
        _clock.Advance(TimeSpan.FromMinutes(1));

        // act
        var result = await CreateService().UpdateAsync(
            new UpdateTaskCommand(task.Id, "new title", task.Description, TaskItemStatus.Completed, ExpectedVersion: 1), CancellationToken.None);

        // assert
        result.Value!.Version.Should().Be(2);
        result.Value.UpdatedAt.Should().Be(_clock.GetUtcNow());
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created, TaskChangeType.Updated);
        var taskEvent = (await GetStoredEventsAsync())[^1];
        taskEvent.Version.Should().Be(2);
        taskEvent.ChangedFields.Should().Equal(TaskEventField.Title, TaskEventField.Status);
    }

    [TestMethod]
    public async Task Update_NoChange_SavesAndSendsNothing()
    {
        // arrange
        var task = await CreateTaskAsync();

        // act
        var result = await CreateService().UpdateAsync(
            new UpdateTaskCommand(task.Id, task.Title, task.Description, task.Status, null), CancellationToken.None);

        // assert
        result.Value!.Version.Should().Be(1);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created);
    }

    [TestMethod]
    public async Task Update_StaleVersion_IsRejectedWithoutSaving()
    {
        // arrange
        var task = await CreateTaskAsync();

        // act
        var result = await CreateService().UpdateAsync(
            new UpdateTaskCommand(task.Id, "new", null, TaskItemStatus.New, ExpectedVersion: 7), CancellationToken.None);

        // assert
        result.Error.Should().Be(OperationError.VersionMismatch);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created);
    }

    [TestMethod]
    public async Task Update_ConcurrentChange_IsReportedWithoutNotification()
    {
        // arrange
        var task = await CreateTaskAsync();
        var loser = CreateService(beforeSave: () => CreateService().UpdateAsync(
            new UpdateTaskCommand(task.Id, "winner", null, TaskItemStatus.New, null), CancellationToken.None));

        // act
        var result = await loser.UpdateAsync(
            new UpdateTaskCommand(task.Id, "loser", null, TaskItemStatus.New, null), CancellationToken.None);

        // assert
        result.Error.Should().Be(OperationError.ConcurrentChange);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created, TaskChangeType.Updated);
        (await CreateService().GetAsync(task.Id, CancellationToken.None)).Value!.Title.Should().Be("winner");
    }

    [TestMethod]
    public async Task Update_UnknownTask_ReturnsNotFound()
    {
        // act
        var result = await CreateService().UpdateAsync(
            new UpdateTaskCommand(Guid.NewGuid(), "title", null, TaskItemStatus.New, null), CancellationToken.None);

        // assert
        result.Error.Should().Be(OperationError.NotFound);
    }

    [TestMethod]
    public async Task Delete_ExistingTask_StoresEventWithNextVersion()
    {
        // arrange
        var task = await CreateTaskAsync();

        // act
        var error = await CreateService().DeleteAsync(task.Id, expectedVersion: 1, CancellationToken.None);

        // assert
        error.Should().Be(OperationError.None);
        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.Tasks.CountAsync()).Should().Be(0);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created, TaskChangeType.Deleted);
        (await GetStoredEventsAsync())[^1].Should().BeEquivalentTo(new { TaskId = task.Id, Version = 2 });
    }

    [TestMethod]
    public async Task Delete_ExpectedFailures_AreReported()
    {
        // arrange
        var task = await CreateTaskAsync();
        var loser = CreateService(beforeSave: () => CreateService().UpdateAsync(
            new UpdateTaskCommand(task.Id, "winner", null, TaskItemStatus.New, null), CancellationToken.None));

        // act
        var unknown = await CreateService().DeleteAsync(Guid.NewGuid(), null, CancellationToken.None);
        var stale = await CreateService().DeleteAsync(task.Id, 9, CancellationToken.None);
        var concurrent = await loser.DeleteAsync(task.Id, null, CancellationToken.None);

        // assert
        unknown.Should().Be(OperationError.NotFound);
        stale.Should().Be(OperationError.VersionMismatch);
        concurrent.Should().Be(OperationError.ConcurrentChange);
        await ShouldHaveStoredAndSentAsync(TaskChangeType.Created, TaskChangeType.Updated);
    }

    /// <summary>Creates a service with its own database context, like a separate request.</summary>
    private TaskService CreateService(Func<Task>? beforeSave = null)
    {
        var context = beforeSave is null
            ? Containers.CreateDbContext(_connectionString)
            : Containers.CreateDbContext(_connectionString, new BeforeSaveInterceptor(beforeSave));
        _contexts.Add(context);
        return new TaskService(context, _notifier.Object, _clock, NullLogger<TaskService>.Instance);
    }

    private CreateTaskCommand NewCreateCommand() =>
        new(_fixture.Create<string>(), _fixture.Create<string>(), _fixture.Create<string>(), TaskItemStatus.New);

    private async Task<TaskDto> CreateTaskAsync(CreateTaskCommand? command = null) =>
        (await CreateService().CreateAsync(command ?? NewCreateCommand(), CancellationToken.None)).Value!.Task;

    private async Task<List<TaskChangedEvent>> GetStoredEventsAsync()
    {
        await using var db = Containers.CreateDbContext(_connectionString);
        var payloads = await db.OutboxMessages.OrderBy(message => message.Id).Select(message => message.Payload).ToListAsync();
        return payloads.ConvertAll(payload => TaskEventSerializer.TryDeserialize(System.Text.Encoding.UTF8.GetBytes(payload))!);
    }

    private async Task ShouldHaveStoredAndSentAsync(params TaskChangeType[] expected)
    {
        (await GetStoredEventsAsync()).Select(taskEvent => taskEvent.ChangeType).Should().Equal(expected);
        _notified.Select(taskEvent => taskEvent.ChangeType).Should().Equal(expected);
    }
}
