using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskManagement.IntegrationTests.Infrastructure;

namespace TaskManagement.IntegrationTests;

/// <summary>
/// All three services together. Not parallel, because the test listens to all activities of the process.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SystemTests
{
    private const string Marker = "MARKER7Q2";

    /// <summary>
    /// Sends marked text through success and failure paths, and then looks for it everywhere except in the tasks table.
    /// All services log at the most detailed level that a developer might switch on.
    /// </summary>
    [TestMethod]
    public async Task TaskTextAndSecrets_AppearNowhereOutsideTheTask()
    {
        // arrange
        var spans = new ConcurrentQueue<string>();
        using var activities = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => spans.Enqueue(Describe(activity)),
        };
        ActivitySource.AddActivityListener(activities);

        var connectionString = await Containers.CreateDatabaseAsync();
        var virtualHost = await Containers.CreateVirtualHostAsync();
        await using var syncListener = new SyncListenerService(LogLevel.Debug);
        await using var queueListener = new QueueListenerService(virtualHost, logLevel: LogLevel.Debug);
        await using var api = new ApiService(connectionString, virtualHost, syncListener.Server.CreateHandler(), LogLevel.Debug);
        using var queueClient = queueListener.CreateClient();
        using var client = api.CreateClient();
        await TestHelpers.WaitUntilAsync(async () => (await queueClient.GetAsync("health/ready")).IsSuccessStatusCode, "the listener is ready");

        var key = $"{Marker}-{Guid.NewGuid()}";
        var content = new { title = $"{Marker} title", description = $"{Marker} description" };
        var errors = new List<string>();

        // act: success, repeated request and change
        using var created = await client.PostTaskAsync(content, key);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.ReadAsync<Api.Models.TaskResponse>()).Id;
        await client.PostTaskAsync(content, key);
        await client.PutTaskAsync(id, new { title = $"{Marker} changed", status = "Completed" });

        // act: failures
        await ExpectErrorAsync(client.PostTaskAsync(new { title = $"{Marker} other" }, key), HttpStatusCode.UnprocessableEntity);
        await ExpectErrorAsync(client.PostTaskAsync(new { title = Marker + new string('x', 300) }, key), HttpStatusCode.BadRequest);
        await ExpectErrorAsync(client.PostTaskAsync(new { title = "t", status = Marker }, key), HttpStatusCode.BadRequest);
        await ExpectErrorAsync(client.PostTaskAsync(content, $"{Marker} with space"), HttpStatusCode.BadRequest);
        await ExpectErrorAsync(client.PostAsync(new Uri("api/v1/tasks", UriKind.Relative), new StringContent($"{{\"title\":\"{Marker}", Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);
        await ExpectErrorAsync(client.PutTaskAsync(id, content with { title = "x" }, Marker), HttpStatusCode.BadRequest);
        await ExpectErrorAsync(client.PutTaskAsync(id, new { title = $"{Marker} stale", status = "New" }, "\"1\""), HttpStatusCode.PreconditionFailed);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(number => client.PutTaskAsync(id, new { title = $"{Marker} {number}", status = "New" })));

        // arrange: a constraint that makes the database reject the text
        await using (var db = Containers.CreateDbContext(connectionString))
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE tasks ADD CONSTRAINT ck_test CHECK (title NOT LIKE '%reject%')");
        }

        // act: database error and deletion
        await ExpectErrorAsync(client.PostTaskAsync(new { title = $"{Marker} reject" }, TestHelpers.NewKey()), HttpStatusCode.InternalServerError);
        await client.DeleteAsync($"api/v1/tasks/{id}");
        await TestHelpers.WaitUntilAsync(
            () => queueListener.Logs.Entries.Any(entry => entry.Contains("Received from queue") && entry.Contains("Deleted")), "the deletion has arrived");

        // assert
        syncListener.Logs.Entries.Should().Contain(entry => entry.Contains("Received over HTTP") && entry.Contains("Deleted"));
        spans.Should().NotBeEmpty();
        foreach (var secret in new[] { Marker, Containers.RabbitMqPassword })
        {
            api.Logs.Entries.Should().NotContain(entry => entry.Contains(secret));
            syncListener.Logs.Entries.Should().NotContain(entry => entry.Contains(secret));
            queueListener.Logs.Entries.Should().NotContain(entry => entry.Contains(secret));
            spans.Should().NotContain(span => span.Contains(secret));
            errors.Should().NotContain(error => error.Contains(secret));
        }

        await using var check = Containers.CreateDbContext(connectionString);
        (await check.OutboxMessages.Select(message => message.Payload + message.LastError).ToListAsync())
            .Should().NotBeEmpty().And.NotContain(payload => payload.Contains(Marker));
        (await check.IdempotencyRecords.Select(record => record.KeyHash + record.RequestHash).ToListAsync())
            .Should().NotBeEmpty().And.NotContain(record => record.Contains(Marker));

        async Task ExpectErrorAsync(Task<HttpResponseMessage> request, HttpStatusCode expected)
        {
            using var response = await request;
            response.StatusCode.Should().Be(expected);
            errors.Add($"{response.Headers}{await response.Content.ReadAsStringAsync()}");
        }
    }

    private static string Describe(Activity activity)
    {
        var tags = activity.TagObjects.Concat(activity.Events.SelectMany(item => item.Tags)).Select(tag => $"{tag.Key}={tag.Value}");
        return $"{activity.DisplayName}|{activity.StatusDescription}|{string.Join(';', tags)}";
    }
}
