using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TaskManagement.Application.Persistence;
using TaskManagement.Contracts;
using TaskManagement.Infrastructure.Messaging;
using TaskManagement.Infrastructure.Outbox;
using TaskManagement.Infrastructure.Persistence;
using TaskManagement.IntegrationTests.Infrastructure;

namespace TaskManagement.IntegrationTests;

/// <summary>
/// The dispatcher with a real database and a controllable publisher.
/// </summary>
[TestClass]
public sealed class OutboxDispatcherTests
{
    private readonly RecordingPublisher _publisher = new();
    private string _connectionString = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _connectionString = await Containers.CreateDatabaseAsync();

    [TestMethod]
    public async Task SeveralDispatchers_SendEveryEventOnceAndInOrderPerTask()
    {
        // arrange
        var taskIds = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToList();
        await AddEventsAsync([.. taskIds.SelectMany(id => Enumerable.Range(1, 5).Select(version => (id, version)))]);
        _publisher.Delay = TimeSpan.FromMilliseconds(5);

        // act
        await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            while (await CountWaitingAsync() > 0)
            {
                await DispatchAsync(batchSize: 7);
            }
        }));

        // assert
        _publisher.Sent.Should().HaveCount(100);
        _publisher.MaxParallel.Should().BeGreaterThan(1, "otherwise this test proves nothing");
        foreach (var id in taskIds)
        {
            _publisher.Sent.Where(taskEvent => taskEvent.TaskId == id).Select(taskEvent => taskEvent.Version)
                .Should().Equal(1, 2, 3, 4, 5);
        }
    }

    [TestMethod]
    public async Task RejectedEvent_HoldsBackLaterEventsOfSameTaskOnly()
    {
        // arrange
        var failing = Guid.NewGuid();
        var other = Guid.NewGuid();
        await AddEventsAsync([(failing, 1), (failing, 2), (other, 1)]);
        _publisher.FailFor = taskEvent => taskEvent.TaskId == failing ? new EventPublishException("rejected") : null;

        // act
        await DispatchAsync();
        await DispatchAsync();

        // assert
        _publisher.Sent.Should().ContainSingle().Which.TaskId.Should().Be(other);
        await using var db = Containers.CreateDbContext(_connectionString);
        var waiting = await db.OutboxMessages.Where(message => message.ProcessedAt == null).OrderBy(message => message.TaskVersion).ToListAsync();
        waiting.Select(message => message.TaskVersion).Should().Equal(1, 2);
        waiting[0].Attempts.Should().Be(1, "the second run comes before the next attempt is due");
        waiting[0].LastError.Should().Be("rejected");
        waiting[1].Attempts.Should().Be(0);
    }

    [TestMethod]
    public async Task UnavailableBroker_DoesNotCountAsAttempt()
    {
        // arrange
        await AddEventsAsync([(Guid.NewGuid(), 1), (Guid.NewGuid(), 1)]);
        _publisher.FailFor = _ => new BrokerUnavailableException(new IOException());

        // act
        var result = await DispatchAsync();
        _publisher.FailFor = _ => null;
        var retry = await DispatchAsync();

        // assert
        result.Should().Be(new DispatchResult(Claimed: 2, Published: 0, BrokerAvailable: false));
        retry.Published.Should().Be(2);
        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.OutboxMessages.SumAsync(message => message.Attempts)).Should().Be(0);
    }

    [TestMethod]
    public async Task Cleanup_PurgesOldRowsButNeverWaitingEvents()
    {
        // arrange
        var now = DateTimeOffset.UtcNow;
        await using (var db = Containers.CreateDbContext(_connectionString))
        {
            var oldSent = NewMessage(Guid.NewGuid(), 1, now.AddDays(-30));
            oldSent.MarkPublished(now.AddDays(-8));
            var recentlySent = NewMessage(Guid.NewGuid(), 2, now.AddDays(-30));
            recentlySent.MarkPublished(now.AddDays(-6));
            db.OutboxMessages.AddRange(oldSent, recentlySent, NewMessage(Guid.NewGuid(), 3, now.AddDays(-30)));
            db.IdempotencyRecords.AddRange(NewRecord("old", now.AddDays(-8)), NewRecord("recent", now.AddDays(-6)));
            await db.SaveChangesAsync();
        }

        await using var provider = new ServiceCollection()
            .AddDbContext<TaskManagementDbContext>(options => options.UseTaskDatabase(_connectionString))
            .BuildServiceProvider();
        using var worker = new CleanupWorker(
            provider.GetRequiredService<IServiceScopeFactory>(), Options.Create(new OutboxOptions()), TimeProvider.System, NullLogger<CleanupWorker>.Instance);

        // act
        await worker.CleanUpAsync(CancellationToken.None);

        // assert
        await using var check = Containers.CreateDbContext(_connectionString);
        (await check.OutboxMessages.Select(message => message.TaskVersion).ToListAsync()).Should().BeEquivalentTo([2, 3]);
        (await check.IdempotencyRecords.Select(record => record.KeyHash).ToListAsync()).Should().Equal("recent");
    }

    private async Task<DispatchResult> DispatchAsync(int batchSize = 50)
    {
        await using var db = Containers.CreateDbContext(_connectionString);
        return await new OutboxDispatcher(
            db, _publisher, Options.Create(new OutboxOptions { BatchSize = batchSize }), TimeProvider.System, NullLogger<OutboxDispatcher>.Instance)
            .DispatchBatchAsync(CancellationToken.None);
    }

    private async Task AddEventsAsync(IReadOnlyList<(Guid TaskId, int Version)> events)
    {
        await using var db = Containers.CreateDbContext(_connectionString);
        db.OutboxMessages.AddRange(events.Select(item => NewMessage(item.TaskId, item.Version, DateTimeOffset.UtcNow.AddMinutes(-1))));
        await db.SaveChangesAsync();
    }

    private async Task<int> CountWaitingAsync()
    {
        await using var db = Containers.CreateDbContext(_connectionString);
        return await db.OutboxMessages.CountAsync(message => message.ProcessedAt == null);
    }

    private static IdempotencyRecord NewRecord(string key, DateTimeOffset createdAt) =>
        new() { KeyHash = key, RequestHash = "hash", TaskId = Guid.NewGuid(), CreatedAt = createdAt };

    private static OutboxMessage NewMessage(Guid taskId, int version, DateTimeOffset occurredAt) => new()
    {
        TaskId = taskId,
        TaskVersion = version,
        OccurredAt = occurredAt,
        NextAttemptAt = occurredAt,
        Payload = TaskEventSerializer.Serialize(new TaskChangedEvent
        {
            EventId = Guid.NewGuid(),
            TaskId = taskId,
            ChangeType = version == 1 ? TaskChangeType.Created : TaskChangeType.Updated,
            Status = TaskEventStatus.New,
            Version = version,
            OccurredAt = occurredAt,
        }),
    };
}
