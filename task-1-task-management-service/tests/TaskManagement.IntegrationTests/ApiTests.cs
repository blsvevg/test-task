using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Models;
using TaskManagement.Domain;
using TaskManagement.IntegrationTests.Infrastructure;

namespace TaskManagement.IntegrationTests;

/// <summary>
/// The API with a real database. Neither the broker nor the synchronous listener is reachable, which also proves
/// that requests succeed without them.
/// </summary>
[TestClass]
public sealed class ApiTests
{
    private string _connectionString = null!;
    private ApiService _api = null!;
    private HttpClient _client = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _connectionString = await Containers.CreateDatabaseAsync();
        _api = new ApiService(_connectionString);
        _client = _api.CreateClient();
    }

    [TestCleanup]
    public async Task CleanupAsync() => await _api.DisposeAsync();

    [TestMethod]
    public async Task Lifecycle_CreateReadUpdateDelete()
    {
        // act
        using var created = await _client.PostTaskAsync(new { title = " Buy milk ", description = "2 litres" }, TestHelpers.NewKey());

        // assert
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.ETag!.Tag.Should().Be("\"1\"");
        created.Headers.CacheControl!.NoStore.Should().BeTrue();
        var task = await created.ReadAsync<TaskResponse>();
        task.Title.Should().Be("Buy milk");
        task.Status.Should().Be(TaskItemStatus.New);
        task.UpdatedAt.Should().Be(task.CreatedAt);

        // act
        var read = await _client.GetFromJsonAsync<TaskResponse>(created.Headers.Location, TestHelpers.Json);

        // assert
        read.Should().BeEquivalentTo(task);

        // act
        using var updated = await _client.PutTaskAsync(task.Id, new { title = "Buy milk", status = "Completed" }, "\"1\"");

        // assert
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        var changed = await updated.ReadAsync<TaskResponse>();
        changed.Description.Should().BeNull();
        changed.Status.Should().Be(TaskItemStatus.Completed);
        changed.Version.Should().Be(2);
        changed.CreatedAt.Should().Be(task.CreatedAt);
        changed.UpdatedAt.Should().BeAfter(task.UpdatedAt);

        // act
        using var deleted = await _client.DeleteAsync($"api/v1/tasks/{task.Id}");
        using var readAgain = await _client.GetAsync($"api/v1/tasks/{task.Id}");
        using var deletedAgain = await _client.DeleteAsync($"api/v1/tasks/{task.Id}");

        // assert
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        readAgain.StatusCode.Should().Be(HttpStatusCode.NotFound);
        deletedAgain.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.OutboxMessages.OrderBy(message => message.Id).Select(message => message.TaskVersion).ToListAsync())
            .Should().Equal(1, 2, 3);
    }

    [TestMethod]
    public async Task Create_InvalidContent_ReturnsBadRequestWithoutEcho()
    {
        // arrange
        var invalid = new object[]
        {
            new { },
            new { title = "   " },
            new { title = "SECRET" + new string('x', 200) },
            new { title = "SECRET\0" },
            new { title = "title", description = "SECRET" + new string('x', 4000) },
            new { title = "title", status = "SECRET" },
            new { title = "title", status = 1 },
        };

        foreach (var content in invalid)
        {
            // act
            using var response = await _client.PostTaskAsync(content, TestHelpers.NewKey());

            // assert
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
            (await response.Content.ReadAsStringAsync()).Should().NotContain("SECRET");
        }
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("too-short")]
    [DataRow("contains a space in it")]
    public async Task Create_MissingOrMalformedKey_ReturnsBadRequest(string? key)
    {
        // act
        using var response = await _client.PostTaskAsync(new { title = "title" }, key);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Idempotency-Key");
    }

    [TestMethod]
    public async Task Create_RetryTable()
    {
        // arrange
        var key = TestHelpers.NewKey();
        var content = new { title = "title", description = "description" };

        // act
        using var first = await _client.PostTaskAsync(content, key);

        // assert
        var task = await first.ReadAsync<TaskResponse>();
        first.Headers.Contains("Idempotency-Replayed").Should().BeFalse();

        // act
        using var repeated = await _client.PostTaskAsync(content, key);

        // assert
        repeated.StatusCode.Should().Be(HttpStatusCode.Created);
        repeated.Headers.GetValues("Idempotency-Replayed").Should().Equal("true");
        (await repeated.ReadAsync<TaskResponse>()).Should().BeEquivalentTo(task);

        // act
        using var different = await _client.PostTaskAsync(content with { title = "other" }, key);

        // assert
        different.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // act
        await _client.DeleteAsync($"api/v1/tasks/{task.Id}");
        using var afterDeletion = await _client.PostTaskAsync(content, key);

        // assert
        afterDeletion.StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    [TestMethod]
    public async Task Create_ManySimultaneousRetries_CreateOneTaskAndOneEvent()
    {
        // arrange
        var key = TestHelpers.NewKey();

        // act
        var responses = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => _client.PostTaskAsync(new { title = "title" }, key)));

        // assert
        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.Created);
        var tasks = await Task.WhenAll(responses.Select(response => response.ReadAsync<TaskResponse>()));
        tasks.Select(task => task.Id).Distinct().Should().ContainSingle();
        responses.Count(response => !response.Headers.Contains("Idempotency-Replayed")).Should().Be(1);

        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.Tasks.CountAsync()).Should().Be(1);
        (await db.OutboxMessages.CountAsync()).Should().Be(1);
    }

    [TestMethod]
    public async Task StaleOrMalformedIfMatch_IsRejected()
    {
        // arrange
        var task = await _client.CreateTaskAsync();
        await _client.PutTaskAsync(task.Id, new { title = "changed", status = "New" });

        // act
        using var stale = await _client.PutTaskAsync(task.Id, new { title = "stale", status = "New" }, "\"1\"");
        using var malformed = await _client.PutTaskAsync(task.Id, new { title = "stale", status = "New" }, "one");
        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"api/v1/tasks/{task.Id}");
        delete.Headers.TryAddWithoutValidation("If-Match", "\"1\"");
        using var staleDelete = await _client.SendAsync(delete);

        // assert
        stale.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        malformed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        staleDelete.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        (await _client.GetFromJsonAsync<TaskResponse>($"api/v1/tasks/{task.Id}", TestHelpers.Json))!.Title.Should().Be("changed");
    }

    [TestMethod]
    public async Task SimultaneousWrites_SucceedOrReportConflict_AndEveryChangeHasOneEvent()
    {
        // arrange
        var task = await _client.CreateTaskAsync();

        // act
        var responses = await Task.WhenAll(Enumerable.Range(0, 30)
            .Select(number => _client.PutTaskAsync(task.Id, new { title = $"title {number}", status = "New" })));

        // assert
        var statuses = responses.Select(response => response.StatusCode).ToList();
        statuses.Should().OnlyContain(status => status == HttpStatusCode.OK || status == HttpStatusCode.Conflict);
        statuses.Should().Contain(HttpStatusCode.Conflict, "otherwise this test proves nothing");
        var successes = statuses.Count(status => status == HttpStatusCode.OK);

        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.Tasks.SingleAsync()).Version.Should().Be(1 + successes);
        (await db.OutboxMessages.OrderBy(message => message.TaskVersion).Select(message => message.TaskVersion).ToListAsync())
            .Should().Equal(Enumerable.Range(1, 1 + successes));
    }

    [TestMethod]
    public async Task Update_WithoutDifference_CreatesNoEvent()
    {
        // arrange
        var task = await _client.CreateTaskAsync();

        // act
        using var response = await _client.PutTaskAsync(task.Id, new { title = task.Title, status = "New" });

        // assert
        response.Headers.ETag!.Tag.Should().Be("\"1\"");
        await using var db = Containers.CreateDbContext(_connectionString);
        (await db.OutboxMessages.CountAsync()).Should().Be(1);
    }

    [TestMethod]
    public async Task List_FiltersAndPagesNewestFirst()
    {
        // arrange
        for (var number = 1; number <= 5; number++)
        {
            await _client.CreateTaskAsync($"task {number}", number == 3 ? "Completed" : "New");
        }

        // act
        var firstPage = await ListAsync("?pageSize=2");
        var lastPage = await ListAsync("?pageSize=2&page=3");
        var completed = await ListAsync("?status=Completed");
        var beyondEnd = await ListAsync("?page=1000000&pageSize=100");

        // assert
        firstPage.Items.Select(task => task.Title).Should().Equal("task 5", "task 4");
        firstPage.TotalCount.Should().Be(5);
        lastPage.Items.Select(task => task.Title).Should().Equal("task 1");
        completed.Items.Select(task => task.Title).Should().Equal("task 3");
        beyondEnd.Items.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow("?pageSize=101")]
    [DataRow("?pageSize=0")]
    [DataRow("?page=0")]
    [DataRow("?status=SECRET")]
    [DataRow("?status=99")]
    public async Task List_InvalidQuery_ReturnsBadRequestWithoutEcho(string query)
    {
        // act
        using var response = await _client.GetAsync($"api/v1/tasks{query}");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("SECRET");
    }

    [TestMethod]
    public async Task Health_IgnoresBrokerButNeedsDatabase()
    {
        // arrange
        await using var withoutDatabase = new ApiService("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2");
        using var clientWithoutDatabase = withoutDatabase.CreateClient();

        // act
        using var live = await _client.GetAsync("health/live");
        using var ready = await _client.GetAsync("health/ready");
        using var liveWithoutDatabase = await clientWithoutDatabase.GetAsync("health/live");
        using var readyWithoutDatabase = await clientWithoutDatabase.GetAsync("health/ready");

        // assert
        live.StatusCode.Should().Be(HttpStatusCode.OK);
        ready.StatusCode.Should().Be(HttpStatusCode.OK);
        liveWithoutDatabase.StatusCode.Should().Be(HttpStatusCode.OK);
        readyWithoutDatabase.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    private async Task<TaskListResponse> ListAsync(string query) =>
        (await _client.GetFromJsonAsync<TaskListResponse>($"api/v1/tasks{query}", TestHelpers.Json))!;
}
