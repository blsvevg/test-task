using System.Text;
using TaskManagement.Contracts;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class EventContractTests
{
    private const string ValidJson = """
        {"eventId":"7f1d1a53-0a3f-4b0e-9d3c-0a1b2c3d4e5f","taskId":"2b0f6b1e-6a43-4f43-8a0e-1f2e3d4c5b6a","changeType":"Updated",
         "status":"InProgress","version":2,"occurredAt":"2026-01-02T03:04:05+00:00","changedFields":["Title"]}
        """;

    [TestMethod]
    public void RoundTrip_KeepsAllValues()
    {
        // arrange
        var taskEvent = TestEvents.New();

        // act
        var result = TaskEventSerializer.TryDeserialize(Encoding.UTF8.GetBytes(TaskEventSerializer.Serialize(taskEvent)));

        // assert
        result.Should().BeEquivalentTo(taskEvent);
    }

    /// <summary>Guards the wire format: messages of an older version may still be waiting during a deployment.</summary>
    [TestMethod]
    public void Deserialize_PublishedFormat_StaysReadable()
    {
        // arrange
        var json = ValidJson.Replace("\"version\"", "\"unknownNewField\":1,\"version\"");

        // act
        var result = TaskEventSerializer.TryDeserialize(Encoding.UTF8.GetBytes(json));

        // assert
        result.Should().NotBeNull();
        result!.ChangeType.Should().Be(TaskChangeType.Updated);
        result.ChangedFields.Should().Equal(TaskEventField.Title);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not json")]
    [DataRow("null")]
    [DataRow("{}")]
    public void Deserialize_NotAnEvent_ReturnsNull(string json)
    {
        // act
        var result = TaskEventSerializer.TryDeserialize(Encoding.UTF8.GetBytes(json));

        // assert
        result.Should().BeNull();
    }

    [TestMethod]
    [DataRow("\"version\":2", "\"version\":0")]
    [DataRow("\"Updated\"", "\"Unknown\"")]
    [DataRow("\"Updated\"", "1")]
    [DataRow("7f1d1a53-0a3f-4b0e-9d3c-0a1b2c3d4e5f", "00000000-0000-0000-0000-000000000000")]
    [DataRow("[\"Title\"]", "null")]
    public void Deserialize_InvalidValue_ReturnsNull(string valid, string invalid)
    {
        // arrange
        var json = ValidJson.Replace(valid, invalid);

        // act
        var result = TaskEventSerializer.TryDeserialize(Encoding.UTF8.GetBytes(json));

        // assert
        result.Should().BeNull();
    }

    [TestMethod]
    [DataRow(TaskChangeType.Created, "task.created")]
    [DataRow(TaskChangeType.Updated, "task.updated")]
    [DataRow(TaskChangeType.Deleted, "task.deleted")]
    public void RoutingKey_MatchesKindOfChange(TaskChangeType changeType, string expected)
    {
        // act
        var routingKey = TaskEventRouting.GetRoutingKey(changeType);

        // assert
        routingKey.Should().Be(expected);
    }

    /// <summary>Text properties would be a way for task text to leave the service.</summary>
    [TestMethod]
    public void Event_HasNoTextProperties()
    {
        // act
        var properties = typeof(TaskChangedEvent).GetProperties();

        // assert
        properties.Should().NotContain(property => property.PropertyType == typeof(string));
    }
}
