using System.Net;
using System.Net.Http.Json;

namespace TaskManagement.DemoSeeder;

/// <summary>
/// The parts of the public task API that the seeder needs.
/// </summary>
/// <param name="httpClient">Client with the base address of the API.</param>
internal sealed class TaskApiClient(HttpClient httpClient)
{
    private const string TasksPath = "api/v1/tasks";
    private const int PageSize = 100;

    /// <summary>
    /// Gets the titles of all tasks.
    /// </summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>All titles.</returns>
    public async Task<IReadOnlySet<string>> GetTitlesAsync(CancellationToken cancellationToken)
    {
        var titles = new HashSet<string>(StringComparer.Ordinal);
        for (var page = 1; ; page++)
        {
            var result = await httpClient.GetFromJsonAsync<TaskPage>(
                $"{TasksPath}?page={page}&pageSize={PageSize}", cancellationToken);
            var items = result?.Items ?? [];
            titles.UnionWith(items.Select(item => item.Title));
            if (items.Count < PageSize)
            {
                return titles;
            }
        }
    }

    /// <summary>
    /// Creates a task.
    /// </summary>
    /// <param name="task">Content.</param>
    /// <param name="idempotencyKey">Key that stays the same on every run.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Identifier of the new task, or <see langword="null"/> if an earlier run has already created it.</returns>
    public async Task<Guid?> CreateAsync(DemoTask task, string idempotencyKey, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, TasksPath)
        {
            Content = JsonContent.Create(new TaskContent(task.Title, task.Description, task.InitialStatus)),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Gone || response.Headers.Contains("Idempotency-Replayed"))
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<TaskSummary>(cancellationToken);
        return created?.Id ?? throw new InvalidOperationException("The API returned no task.");
    }

    /// <summary>
    /// Changes the status of a task.
    /// </summary>
    /// <param name="id">Identifier of the task.</param>
    /// <param name="task">Content.</param>
    /// <param name="status">New status.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    public async Task UpdateStatusAsync(Guid id, DemoTask task, string status, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsJsonAsync(
            $"{TasksPath}/{id}", new TaskContent(task.Title, task.Description, status), cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Deletes a task.
    /// </summary>
    /// <param name="id">Identifier of the task.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the task is deleted.</returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        using var response = await httpClient.DeleteAsync(new Uri($"{TasksPath}/{id}", UriKind.Relative), cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
