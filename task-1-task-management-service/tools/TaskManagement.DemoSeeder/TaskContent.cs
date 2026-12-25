namespace TaskManagement.DemoSeeder;

/// <summary>Request body.</summary>
/// <param name="Title">Title.</param>
/// <param name="Description">Description.</param>
/// <param name="Status">Status.</param>
internal sealed record TaskContent(string Title, string Description, string Status);
