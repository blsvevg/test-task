using TaskManagement.Contracts;

namespace TaskManagement.UnitTests;

internal static class TestEvents
{
    public static TaskChangedEvent New() => new()
    {
        EventId = Guid.NewGuid(),
        TaskId = Guid.NewGuid(),
        ChangeType = TaskChangeType.Updated,
        Status = TaskEventStatus.InProgress,
        Version = 2,
        OccurredAt = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
        ChangedFields = [TaskEventField.Title, TaskEventField.Status],
    };
}
