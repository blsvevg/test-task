using AutoFixture;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using TaskManagement.Api.Controllers;
using TaskManagement.Api.Models;
using TaskManagement.Api.Validation;
using TaskManagement.Application.Common;
using TaskManagement.Application.Tasks;
using TaskManagement.Domain;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class TasksControllerTests
{
    private readonly Mock<ITaskService> _service = new();
    private readonly TasksController _controller;
    private readonly TaskDto _task = new Fixture().Build<TaskDto>().With(task => task.Version, 3).Create();

    public TasksControllerTests() => _controller = new TasksController(_service.Object)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
    };

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Create_Success_ReturnsCreatedWithHeaders(bool isReplay)
    {
        // arrange
        _service.Setup(service => service.CreateAsync(It.IsAny<CreateTaskCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<CreatedTask>.Success(new CreatedTask(_task, isReplay)));

        // act
        var result = await _controller.CreateAsync("key-1234567890123", new CreateTaskRequest { Title = "title" }, CancellationToken.None);

        // assert
        result.Result.Should().BeOfType<CreatedAtRouteResult>()
            .Which.Value.Should().BeEquivalentTo(_task, options => options.ExcludingMissingMembers());
        _controller.Response.Headers.ETag.ToString().Should().Be("\"3\"");
        _controller.Response.Headers.ContainsKey(TasksController.IdempotencyReplayedHeader).Should().Be(isReplay);
    }

    [TestMethod]
    [DataRow(OperationError.IdempotencyKeyReused, 422)]
    [DataRow(OperationError.AlreadyDeleted, 410)]
    public async Task Create_Failure_MapsToStatus(OperationError error, int expected)
    {
        // arrange
        _service.Setup(service => service.CreateAsync(It.IsAny<CreateTaskCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<CreatedTask>.Failure(error));

        // act
        var result = await _controller.CreateAsync("key-1234567890123", new CreateTaskRequest { Title = "title" }, CancellationToken.None);

        // assert
        StatusOf(result.Result).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(OperationError.NotFound, 404)]
    [DataRow(OperationError.VersionMismatch, 412)]
    [DataRow(OperationError.ConcurrentChange, 409)]
    public async Task UpdateAndDelete_Failure_MapToStatus(OperationError error, int expected)
    {
        // arrange
        _service.Setup(service => service.UpdateAsync(It.IsAny<UpdateTaskCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<TaskDto>.Failure(error));
        _service.Setup(service => service.DeleteAsync(It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(error);

        // act
        var update = await _controller.UpdateAsync(_task.Id, ValidUpdate(), ifMatch: null, CancellationToken.None);
        var delete = await _controller.DeleteAsync(_task.Id, ifMatch: null, CancellationToken.None);

        // assert
        StatusOf(update.Result).Should().Be(expected);
        StatusOf(delete).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow("*", null)]
    [DataRow("\"3\"", 3)]
    public async Task Update_IfMatch_IsPassedAsVersion(string? header, int? expected)
    {
        // arrange
        _service.Setup(service => service.UpdateAsync(It.IsAny<UpdateTaskCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<TaskDto>.Success(_task));

        // act
        await _controller.UpdateAsync(_task.Id, ValidUpdate(), header, CancellationToken.None);

        // assert
        _service.Verify(service => service.UpdateAsync(
            It.Is<UpdateTaskCommand>(command => command.ExpectedVersion == expected), It.IsAny<CancellationToken>()));
    }

    [TestMethod]
    [DataRow("3")]
    [DataRow("\"three\"")]
    [DataRow("W/\"3\"")]
    [DataRow("\"-3\"")]
    [DataRow("\"")]
    public async Task Update_MalformedIfMatch_IsRejected(string header)
    {
        // act
        await _controller.UpdateAsync(_task.Id, ValidUpdate(), header, CancellationToken.None);

        // assert
        _controller.ModelState.IsValid.Should().BeFalse();
        _service.VerifyNoOtherCalls();
    }

    [TestMethod]
    [DataRow("0123456789abcdef", true)]
    [DataRow("7f1d1a53-0a3f-4b0e-9d3c-0a1b2c3d4e5f", true)]
    [DataRow("too-short", false)]
    [DataRow("0123456789 abcdef", false)]
    [DataRow("0123456789abcdéf", false)]
    public void IdempotencyKey_Format(string key, bool expected)
    {
        // act
        var isValid = new IdempotencyKeyAttribute().IsValid(key);

        // assert
        isValid.Should().Be(expected);
    }

    [TestMethod]
    public void IdempotencyKey_LengthLimit()
    {
        // arrange
        var attribute = new IdempotencyKeyAttribute();

        // act
        var longest = attribute.IsValid(new string('k', 128));
        var tooLong = attribute.IsValid(new string('k', 129));

        // assert
        longest.Should().BeTrue();
        tooLong.Should().BeFalse();
    }

    private static UpdateTaskRequest ValidUpdate() => new() { Title = "title", Status = TaskItemStatus.New };

    private static int? StatusOf(ActionResult? result) => result.Should().BeOfType<ObjectResult>().Which.StatusCode;
}
