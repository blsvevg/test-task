namespace TaskManagement.DemoSeeder;

/// <summary>
/// One fictional task and what happens to it after it is created.
/// </summary>
/// <param name="Title">Title. Also used to recognise the task on a later run.</param>
/// <param name="Description">Description.</param>
/// <param name="InitialStatus">Status at creation.</param>
/// <param name="LaterStatuses">Statuses the task then goes through, one update each.</param>
/// <param name="Delete">Whether the task is deleted at the end.</param>
internal sealed record DemoTask(
    string Title,
    string Description,
    string InitialStatus,
    IReadOnlyList<string> LaterStatuses,
    bool Delete = false);
