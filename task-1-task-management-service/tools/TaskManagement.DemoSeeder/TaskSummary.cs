namespace TaskManagement.DemoSeeder;

/// <summary>Task in a response.</summary>
/// <param name="Id">Identifier.</param>
/// <param name="Title">Title.</param>
internal sealed record TaskSummary(Guid Id, string Title);
