using TaskManagement.Application.Tasks;
using TaskManagement.Domain;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class SensitiveTextTests
{
    [TestMethod]
    public void ToString_OfTypesWithTaskText_RevealsNothing()
    {
        // arrange
        var values = new object[]
        {
            new CreateTaskCommand("SECRET", "SECRET", "SECRET", TaskItemStatus.New),
            new UpdateTaskCommand(Guid.NewGuid(), "SECRET", "SECRET", TaskItemStatus.New, null),
            new CreatedTask(new TaskDto(Guid.NewGuid(), "SECRET", "SECRET", TaskItemStatus.New, default, default, 1), false),
        };

        // act
        var texts = values.Select(value => value.ToString());

        // assert
        texts.Should().OnlyContain(text => !text!.Contains("SECRET"));
    }
}
