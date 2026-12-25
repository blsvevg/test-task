using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TaskManagement.Application.Persistence;
using TaskManagement.Infrastructure.Outbox;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class OutboxTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(2, 2)]
    [DataRow(4, 8)]
    [DataRow(6, 30)]
    [DataRow(int.MaxValue, 30)]
    public void Backoff_GrowsUpToLimit(int failures, int expectedSeconds)
    {
        // act
        var delay = ExponentialBackoff.GetDelay(failures, TimeSpan.FromSeconds(30));

        // assert
        delay.Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [TestMethod]
    public void MarkFailed_SchedulesNextAttemptAndShortensError()
    {
        // arrange
        var message = NewMessage();

        // act
        message.MarkFailed(new string('e', 500), Now, TimeSpan.FromSeconds(30));
        message.MarkFailed(new string('e', 500), Now, TimeSpan.FromSeconds(30));

        // assert
        message.Attempts.Should().Be(2);
        message.NextAttemptAt.Should().Be(Now.AddSeconds(2));
        message.LastError.Should().HaveLength(OutboxMessage.LastErrorMaxLength);
        message.ProcessedAt.Should().BeNull();
    }

    [TestMethod]
    public void MarkPublished_ClearsError()
    {
        // arrange
        var message = NewMessage();
        message.MarkFailed("error", Now, TimeSpan.FromSeconds(30));

        // act
        message.MarkPublished(Now);

        // assert
        message.ProcessedAt.Should().Be(Now);
        message.LastError.Should().BeNull();
    }

    [TestMethod]
    [Timeout(10_000)]
    public async Task Worker_SurvivesErrorsAndKeepsDispatching()
    {
        // arrange
        var recovered = new TaskCompletionSource();
        var dispatcher = new Mock<IOutboxDispatcher>();
        dispatcher.SetupSequence(mock => mock.DispatchBatchAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database down"))
            .Returns(() =>
            {
                recovered.SetResult();
                return Task.FromResult(DispatchResult.Empty);
            });
        await using var provider = new ServiceCollection().AddScoped(_ => dispatcher.Object).BuildServiceProvider();
        using var worker = new OutboxDispatcherWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new OutboxOptions { MaxRetryDelay = TimeSpan.FromMilliseconds(20) }),
            TimeProvider.System,
            NullLogger<OutboxDispatcherWorker>.Instance);

        // act
        await worker.StartAsync(CancellationToken.None);
        await recovered.Task;
        await worker.StopAsync(CancellationToken.None);

        // assert
        worker.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
    }

    private static OutboxMessage NewMessage() => new()
    {
        TaskId = Guid.NewGuid(),
        TaskVersion = 1,
        Payload = "{}",
        OccurredAt = Now,
        NextAttemptAt = Now,
    };
}
