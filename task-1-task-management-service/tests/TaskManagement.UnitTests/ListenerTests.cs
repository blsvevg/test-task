using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.Contracts;
using TaskManagement.SyncListener.Controllers;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class ListenerTests
{
    private readonly TaskChangedEvent _event = TestEvents.New();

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
}
