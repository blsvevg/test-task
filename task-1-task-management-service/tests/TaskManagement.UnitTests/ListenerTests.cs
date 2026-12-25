using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskManagement.Contracts;
using TaskManagement.QueueListener;
using TaskManagement.SyncListener.Controllers;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class ListenerTests
{
    private readonly Mock<ITaskEventHandler> _handler = new();
    private readonly TaskChangedEvent _event = TestEvents.New();

    [TestMethod]
    public async Task Queue_HandledEvent_IsAcknowledged()
    {
        // act
        var disposition = await ProcessAsync(TaskEventSerializer.Serialize(_event));

        // assert
        disposition.Should().Be(MessageDisposition.Acknowledge);
        _handler.Verify(handler => handler.HandleAsync(
            It.Is<TaskChangedEvent>(taskEvent => taskEvent.EventId == _event.EventId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task Queue_InvalidMessage_IsDeadLetteredWithoutHandling()
    {
        // act
        var disposition = await ProcessAsync("not an event");

        // assert
        disposition.Should().Be(MessageDisposition.DeadLetter);
        _handler.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task Queue_TemporaryFailure_IsRepeated()
    {
        // arrange
        _handler.SetupSequence(handler => handler.HandleAsync(It.IsAny<TaskChangedEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException())
            .Returns(Task.CompletedTask);

        // act
        var disposition = await ProcessAsync(TaskEventSerializer.Serialize(_event));

        // assert
        disposition.Should().Be(MessageDisposition.Acknowledge);
    }

    [TestMethod]
    public async Task Queue_PermanentFailure_IsDeadLetteredAfterAllAttempts()
    {
        // arrange
        _handler.Setup(handler => handler.HandleAsync(It.IsAny<TaskChangedEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException());

        // act
        var disposition = await ProcessAsync(TaskEventSerializer.Serialize(_event));

        // assert
        disposition.Should().Be(MessageDisposition.DeadLetter);
        _handler.Verify(
            handler => handler.HandleAsync(It.IsAny<TaskChangedEvent>(), It.IsAny<CancellationToken>()),
            Times.Exactly(TaskEventProcessor.MaxAttempts));
    }

    [TestMethod]
    public async Task Queue_Shutdown_LeavesMessageInQueue()
    {
        // arrange
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();
        _handler.Setup(handler => handler.HandleAsync(It.IsAny<TaskChangedEvent>(), stopping.Token))
            .ThrowsAsync(new OperationCanceledException(stopping.Token));

        // act
        var act = () => ProcessAsync(TaskEventSerializer.Serialize(_event), stopping.Token);

        // assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [TestMethod]
    public void Http_ValidEvent_ReturnsNoContent()
    {
        // arrange
        var controller = new TaskEventsController(NullLogger<TaskEventsController>.Instance);

        // act
        var result = controller.Receive(_event);

        // assert
        result.Should().BeOfType<NoContentResult>();
    }

    private Task<MessageDisposition> ProcessAsync(string body, CancellationToken cancellationToken = default) =>
        new TaskEventProcessor(_handler.Object, TimeProvider.System, NullLogger<TaskEventProcessor>.Instance)
            .ProcessAsync(Encoding.UTF8.GetBytes(body), cancellationToken);
}
