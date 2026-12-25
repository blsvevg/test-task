using TaskManagement.Application.Tasks;
using TaskManagement.Domain;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class IdempotencyHasherTests
{
    private static readonly CreateTaskCommand Command = new("key-1234567890123", "title", "description", TaskItemStatus.New);

    [TestMethod]
    public void HashContent_SameContent_IsEqual()
    {
        // arrange
        var sameContent = Command with { Title = " title " };

        // act
        var hash = IdempotencyHasher.HashContent(sameContent);

        // assert
        hash.Should().Be(IdempotencyHasher.HashContent(Command));
    }

    [TestMethod]
    public void HashContent_AnyDifference_ChangesHash()
    {
        // arrange
        var commands = new[]
        {
            Command,
            Command with { Title = "other" },
            Command with { Description = "other" },
            Command with { Description = null },
            Command with { Description = "" },
            Command with { Status = TaskItemStatus.Completed },
            Command with { IdempotencyKey = "other-key-1234567" },
            Command with { Title = "titled", Description = "escription" },
        };

        // act
        var hashes = commands.Select(IdempotencyHasher.HashContent);

        // assert
        hashes.Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void HashKey_DoesNotContainKey()
    {
        // act
        var hash = IdempotencyHasher.HashKey(Command.IdempotencyKey);

        // assert
        hash.Should().HaveLength(64).And.NotContain(Command.IdempotencyKey);
    }
}
