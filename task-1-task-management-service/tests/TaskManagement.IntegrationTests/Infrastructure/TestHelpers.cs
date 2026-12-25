using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TaskManagement.Api.Models;

namespace TaskManagement.IntegrationTests.Infrastructure;

internal static class TestHelpers
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static async Task<HttpResponseMessage> PostTaskAsync(this HttpClient client, object content, string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/tasks") { Content = JsonContent.Create(content) };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PutTaskAsync(this HttpClient client, Guid id, object content, string? ifMatch = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"api/v1/tasks/{id}") { Content = JsonContent.Create(content) };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await client.SendAsync(request);
    }

    public static async Task<TaskResponse> CreateTaskAsync(this HttpClient client, string title = "title", string status = "New")
    {
        using var response = await client.PostTaskAsync(new { title, status }, NewKey());
        response.EnsureSuccessStatusCode();
        return await response.ReadAsync<TaskResponse>();
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    public static string NewKey() => Guid.NewGuid().ToString();

    /// <summary>
    /// Waits until a condition holds. Fails with a clear message instead of a fixed pause that is too short or too long.
    /// </summary>
    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string description)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await condition())
        {
            if (timeout.IsCancellationRequested)
            {
                Assert.Fail($"Timed out waiting until {description}.");
            }

            await Task.Delay(50);
        }
    }

    public static Task WaitUntilAsync(Func<bool> condition, string description) =>
        WaitUntilAsync(() => Task.FromResult(condition()), description);
}
