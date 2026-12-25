namespace TaskManagement.DemoSeeder;

/// <summary>
/// The demo tasks. All content is made up.
/// </summary>
internal static class DemoData
{
    private const string New = "New";
    private const string InProgress = "InProgress";
    private const string Completed = "Completed";

    /// <summary>All demo tasks.</summary>
    public static IReadOnlyList<DemoTask> Tasks { get; } =
    [
        new("Demo: Prepare the quarterly report", "Collect the figures and write a summary.", New, [InProgress, Completed]),
        new("Demo: Order new office chairs", "Four chairs for the meeting room.", New, [InProgress]),
        new("Demo: Update the onboarding guide", "The section about the test environment is outdated.", New, []),
        new("Demo: Plan the team workshop", "Find a date and a room for ten people.", New, [InProgress]),
        new("Demo: Renew the domain name", "Check the price of a longer term first.", New, [Completed]),
        new("Demo: Fix the broken link on the help page", "Reported by two visitors.", InProgress, [Completed]),
        new("Demo: Compare backup providers", "Look at price, restore time and location.", InProgress, []),
        new("Demo: Write release notes", "Cover all changes since the last version.", New, []),
        new("Demo: Clean up old test data", "Keep the last three months.", New, [InProgress, Completed]),
        new("Demo: Review the accessibility checklist", "Start with keyboard navigation.", New, []),
        new("Demo: Schedule the fire drill", "Coordinate with building management.", Completed, []),
        new("Demo: Translate the welcome message", "German and French first.", New, [InProgress]),
        new("Demo: Archive finished projects", "Move them to the read-only area.", Completed, [InProgress]),
        new("Demo: Measure page load times", "Desktop and mobile, three runs each.", New, []),
        new("Demo: Duplicate entry, to be deleted", "Shows what a deletion looks like.", New, [], Delete: true),
    ];
}
