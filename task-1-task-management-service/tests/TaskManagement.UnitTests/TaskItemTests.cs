using AutoFixture;
using TaskManagement.Domain;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class TaskItemTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private readonly Fixture _fixture = new();

    [TestMethod]
    public void Create_ValidInput_SetsAllFields()
    {
        // arrange
        var title = _fixture.Create<string>();
        var description = _fixture.Create<string>();

        // act
        var task = TaskItem.Create($"  {title} ", description, TaskItemStatus.InProgress, Now);

        // assert
        task.Id.Should().NotBeEmpty();
        task.Title.Should().Be(title);
        task.Description.Should().Be(description);
        task.Status.Should().Be(TaskItemStatus.InProgress);
        task.CreatedAt.Should().Be(Now);
        task.UpdatedAt.Should().Be(Now);
        task.Version.Should().Be(1);
    }

    [TestMethod]
    public void Create_TimeWithOffsetAndTicks_StoresUtcMicroseconds()
    {
        // arrange
        var local = new DateTimeOffset(2026, 1, 2, 5, 4, 5, TimeSpan.FromHours(2)).AddTicks(1234567);

        // act
        var task = TaskItem.Create("title", null, TaskItemStatus.New, local);

        // assert
        task.CreatedAt.Should().Be(Now.AddTicks(1234560));
        task.CreatedAt.Offset.Should().Be(TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("nul\0character")]
    public void Create_InvalidTitle_Throws(string title)
    {
        // act
        var act = () => TaskItem.Create(title, null, TaskItemStatus.New, Now);

        // assert
        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void Create_LengthLimits_AreInclusive()
    {
        // arrange
        var longestTitle = new string('t', TaskItem.TitleMaxLength);
        var longestDescription = new string('d', TaskItem.DescriptionMaxLength);

        // act
        var valid = () => TaskItem.Create(longestTitle, longestDescription, TaskItemStatus.New, Now);
        var longTitle = () => TaskItem.Create(longestTitle + "t", null, TaskItemStatus.New, Now);
        var longDescription = () => TaskItem.Create("title", longestDescription + "d", TaskItemStatus.New, Now);

        // assert
        valid.Should().NotThrow();
        longTitle.Should().Throw<ArgumentException>();
        longDescription.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void Create_InvalidText_ExceptionDoesNotRevealIt()
    {
        // arrange
        var secret = "SECRET" + new string('x', TaskItem.DescriptionMaxLength);

        // act
        var title = () => TaskItem.Create(secret, null, TaskItemStatus.New, Now);
        var description = () => TaskItem.Create("title", secret, TaskItemStatus.New, Now);

        // assert
        title.Should().Throw<ArgumentException>().Which.ToString().Should().NotContain("SECRET");
        description.Should().Throw<ArgumentException>().Which.ToString().Should().NotContain("SECRET");
    }

    [TestMethod]
    public void Create_UnknownStatus_Throws()
    {
        // act
        var act = () => TaskItem.Create("title", null, (TaskItemStatus)99, Now);

        // assert
        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void Update_ChangedFields_ReportsThemAndRaisesVersion()
    {
        // arrange
        var task = TaskItem.Create("old", "same", TaskItemStatus.New, Now);

        // act
        var changed = task.Update("new", "same", TaskItemStatus.Completed, Now.AddMinutes(1));

        // assert
        changed.Should().Equal(TaskItemField.Title, TaskItemField.Status);
        task.Version.Should().Be(2);
        task.CreatedAt.Should().Be(Now);
        task.UpdatedAt.Should().Be(Now.AddMinutes(1));
    }

    [TestMethod]
    public void Update_SameContent_ChangesNothing()
    {
        // arrange
        var task = TaskItem.Create("title", null, TaskItemStatus.New, Now);

        // act
        var changed = task.Update(" title ", null, TaskItemStatus.New, Now.AddMinutes(1));

        // assert
        changed.Should().BeEmpty();
        task.Version.Should().Be(1);
        task.UpdatedAt.Should().Be(Now);
    }

    [TestMethod]
    public void Update_InvalidInput_LeavesTaskUntouched()
    {
        // arrange
        var task = TaskItem.Create("title", null, TaskItemStatus.New, Now);

        // act
        var act = () => task.Update("new title", new string('d', TaskItem.DescriptionMaxLength + 1), TaskItemStatus.Completed, Now);

        // assert
        act.Should().Throw<ArgumentException>();
        task.Title.Should().Be("title");
        task.Status.Should().Be(TaskItemStatus.New);
        task.Version.Should().Be(1);
    }

    [TestMethod]
    public void Update_ClockBehind_DoesNotMoveUpdatedAtBack()
    {
        // arrange
        var task = TaskItem.Create("title", null, TaskItemStatus.New, Now);

        // act
        task.Update("new title", null, TaskItemStatus.New, Now.AddSeconds(-5));

        // assert
        task.UpdatedAt.Should().Be(Now);
    }

    [TestMethod]
    [DataRow(TaskItemStatus.Completed, TaskItemStatus.New)]
    [DataRow(TaskItemStatus.New, TaskItemStatus.Completed)]
    [DataRow(TaskItemStatus.InProgress, TaskItemStatus.New)]
    public void Update_AnyStatusChange_IsAllowed(TaskItemStatus from, TaskItemStatus to)
    {
        // arrange
        var task = TaskItem.Create("title", null, from, Now);

        // act
        task.Update("title", null, to, Now);

        // assert
        task.Status.Should().Be(to);
    }
}
