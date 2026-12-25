using System.Text;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using TaskManagement.Contracts;
using TaskManagement.IntegrationTests.Infrastructure;
using TaskManagement.QueueListener;

namespace TaskManagement.IntegrationTests;

/// <summary>
/// Events on their way from the API through RabbitMQ to the queue listener.
/// </summary>
[TestClass]
public sealed class MessagingTests
{
    private const string DeadLetterQueue = "task-events.logger.dlq";
    private string _connectionString = null!;
    private string _virtualHost = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _connectionString = await Containers.CreateDatabaseAsync();
        _virtualHost = await Containers.CreateVirtualHostAsync();
    }

    [TestMethod]
    public async Task Changes_ReachListenerInOrder()
    {
        // arrange
        var handler = new RecordingHandler();
        await using var listener = await StartListenerAsync(handler);
        await using var api = new ApiService(_connectionString, _virtualHost);
        using var client = api.CreateClient();

        // act
        var task = await client.CreateTaskAsync();
        await client.PutTaskAsync(task.Id, new { title = "title", status = "Completed" });
        await client.DeleteAsync($"api/v1/tasks/{task.Id}");

        // assert
        await TestHelpers.WaitUntilAsync(() => handler.Received.Count >= 3, "three events have arrived");
        handler.Received.Select(taskEvent => (taskEvent.TaskId, taskEvent.ChangeType, taskEvent.Version)).Should().Equal(
            (task.Id, TaskChangeType.Created, 1),
            (task.Id, TaskChangeType.Updated, 2),
            (task.Id, TaskChangeType.Deleted, 3));
    }

    [TestMethod]
    public async Task EventWithoutQueue_WaitsInOutboxUntilListenerStarts()
    {
        // arrange
        await using var api = new ApiService(_connectionString, _virtualHost);
        using var client = api.CreateClient();
        var task = await client.CreateTaskAsync();
        await TestHelpers.WaitUntilAsync(async () =>
        {
            await using var db = Containers.CreateDbContext(_connectionString);
            return await db.OutboxMessages.AnyAsync(message => message.Attempts > 0 && message.ProcessedAt == null);
        }, "the broker has returned the event");

        // act
        var handler = new RecordingHandler();
        await using var listener = await StartListenerAsync(handler);

        // assert
        await TestHelpers.WaitUntilAsync(() => !handler.Received.IsEmpty, "the event has arrived");
        handler.Received.Should().ContainSingle().Which.TaskId.Should().Be(task.Id);
    }

    [TestMethod]
    public async Task MalformedMessage_GoesToDeadLetterQueueAndDoesNotBlock()
    {
        // arrange
        var handler = new RecordingHandler();
        await using var listener = await StartListenerAsync(handler);
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();
        var valid = NewEvent();

        // act
        await PublishAsync(channel, "not an event");
        await PublishAsync(channel, TaskEventSerializer.Serialize(valid));

        // assert
        await TestHelpers.WaitUntilAsync(() => !handler.Received.IsEmpty, "the valid event has arrived");
        handler.Received.Should().ContainSingle().Which.EventId.Should().Be(valid.EventId);
        (await ReadDeadLetterAsync(channel)).Should().Be("not an event");
    }

    [TestMethod]
    public async Task PermanentlyFailingEvent_GoesToDeadLetterQueue()
    {
        // arrange
        var failing = NewEvent();
        var handler = new RecordingHandler { FailFor = taskEvent => taskEvent.EventId == failing.EventId };
        await using var listener = await StartListenerAsync(handler);
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();
        var next = NewEvent();

        // act
        await PublishAsync(channel, TaskEventSerializer.Serialize(failing));
        await PublishAsync(channel, TaskEventSerializer.Serialize(next));

        // assert
        TaskEventSerializer.TryDeserialize(Encoding.UTF8.GetBytes(await ReadDeadLetterAsync(channel)))!.EventId.Should().Be(failing.EventId);
        handler.Attempts.Should().BeGreaterThanOrEqualTo(3);
        await TestHelpers.WaitUntilAsync(() => handler.Received.Any(taskEvent => taskEvent.EventId == next.EventId), "the next event has arrived");
    }

    [TestMethod]
    public async Task SecondListener_TakesOverWhenActiveOneStops()
    {
        // arrange
        var first = new RecordingHandler();
        var second = new RecordingHandler();
        var active = await StartListenerAsync(first);
        await using var standby = await StartListenerAsync(second);
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();

        // act
        await PublishAsync(channel, TaskEventSerializer.Serialize(NewEvent()));
        await TestHelpers.WaitUntilAsync(() => !first.Received.IsEmpty, "the active listener has received the event");

        // assert
        second.Received.Should().BeEmpty();

        // act
        await active.DisposeAsync();
        await PublishAsync(channel, TaskEventSerializer.Serialize(NewEvent()));

        // assert
        await TestHelpers.WaitUntilAsync(() => !second.Received.IsEmpty, "the standby listener has taken over");
    }

    private async Task<QueueListenerService> StartListenerAsync(ITaskEventHandler handler)
    {
        var listener = new QueueListenerService(_virtualHost, handler);
        using var client = listener.CreateClient();
        await TestHelpers.WaitUntilAsync(async () => (await client.GetAsync("health/ready")).IsSuccessStatusCode, "the listener is ready");
        return listener;
    }

    private Task<IConnection> ConnectAsync() => new ConnectionFactory
    {
        HostName = Containers.RabbitMqHost,
        Port = Containers.RabbitMqPort,
        VirtualHost = _virtualHost,
        UserName = Containers.RabbitMqUser,
        Password = Containers.RabbitMqPassword,
    }.CreateConnectionAsync();

    private static async Task PublishAsync(IChannel channel, string body) =>
        await channel.BasicPublishAsync(TaskEventRouting.ExchangeName, "task.updated", Encoding.UTF8.GetBytes(body));

    private static async Task<string> ReadDeadLetterAsync(IChannel channel)
    {
        BasicGetResult? result = null;
        await TestHelpers.WaitUntilAsync(
            async () => (result = await channel.BasicGetAsync(DeadLetterQueue, autoAck: true)) is not null, "a dead letter has arrived");
        return Encoding.UTF8.GetString(result!.Body.Span);
    }

    private static TaskChangedEvent NewEvent() => new()
    {
        EventId = Guid.NewGuid(),
        TaskId = Guid.NewGuid(),
        ChangeType = TaskChangeType.Updated,
        Status = TaskEventStatus.New,
        Version = 2,
        OccurredAt = DateTimeOffset.UtcNow,
    };
}
