namespace TaskManagement.DemoSeeder;

/// <summary>Page in a response.</summary>
/// <param name="Items">Tasks on the page.</param>
internal sealed record TaskPage(IReadOnlyList<TaskSummary> Items);
