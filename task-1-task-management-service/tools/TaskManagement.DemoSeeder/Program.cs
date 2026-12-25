using System.Globalization;
using TaskManagement.DemoSeeder;

// Loads demo tasks through the public API, so that every step also produces events and traces.
// Safe to run again: existing demo tasks are skipped.
const string ApiUrlSetting = "TASK_API_URL";

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, arguments) =>
{
    arguments.Cancel = true;
    cancellation.Cancel();
};

var apiUrl = Environment.GetEnvironmentVariable(ApiUrlSetting) ?? "http://localhost:8080";
using var httpClient = new HttpClient { BaseAddress = new Uri(apiUrl), Timeout = TimeSpan.FromSeconds(30) };
var api = new TaskApiClient(httpClient);

try
{
    var existingTitles = await api.GetTitlesAsync(cancellation.Token);
    int created = 0, updated = 0, deleted = 0;

    for (var index = 0; index < DemoData.Tasks.Count; index++)
    {
        var task = DemoData.Tasks[index];
        if (existingTitles.Contains(task.Title))
        {
            continue;
        }

        var key = string.Create(CultureInfo.InvariantCulture, $"demo-seeder-task-{index:D3}");
        if (await api.CreateAsync(task, key, cancellation.Token) is not { } id)
        {
            continue;
        }

        created++;
        foreach (var status in task.LaterStatuses)
        {
            await api.UpdateStatusAsync(id, task, status, cancellation.Token);
            updated++;
        }

        if (task.Delete)
        {
            await api.DeleteAsync(id, cancellation.Token);
            deleted++;
        }
    }

    Console.WriteLine($"Demo data ready: {created} created, {updated} updated, {deleted} deleted, {DemoData.Tasks.Count - created} skipped.");
    return 0;
}
catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or InvalidOperationException)
{
    Console.Error.WriteLine($"Loading demo data failed: {exception.Message}");
    return 1;
}
