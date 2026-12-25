using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using TaskManagement.Contracts;
using TaskManagement.Infrastructure.Notifications;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class HttpTaskChangeNotifierTests
{
    [TestMethod]
    public async Task Notify_SendsReadableEventToListener()
    {
        // arrange
        var taskEvent = TestEvents.New();
        byte[]? body = null;
        Uri? uri = null;

        // act
        await Notify(taskEvent, async request =>
        {
            uri = request.RequestUri;
            body = await request.Content!.ReadAsByteArrayAsync();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        // assert
        uri.Should().Be(new Uri("http://listener/api/v1/task-events"));
        TaskEventSerializer.TryDeserialize(body).Should().BeEquivalentTo(taskEvent);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.BadRequest)]
    [DataRow(HttpStatusCode.InternalServerError)]
    public async Task Notify_ListenerAnswersWithError_DoesNotThrow(HttpStatusCode status)
    {
        // act
        var act = () => Notify(TestEvents.New(), _ => Task.FromResult(new HttpResponseMessage(status)));

        // assert
        await act.Should().NotThrowAsync();
    }

    [TestMethod]
    public async Task Notify_ListenerUnreachable_DoesNotThrow()
    {
        // arrange
        var exceptions = new Exception[] { new HttpRequestException(), new TaskCanceledException(), new TimeoutException() };

        foreach (var exception in exceptions)
        {
            // act
            var act = () => Notify(TestEvents.New(), _ => throw exception);

            // assert
            await act.Should().NotThrowAsync();
        }
    }

    private static async Task Notify(TaskChangedEvent taskEvent, Func<HttpRequestMessage, Task<HttpResponseMessage>> respond)
    {
        using var handler = new StubHttpMessageHandler(respond);
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://listener") };
        await new HttpTaskChangeNotifier(client, NullLogger<HttpTaskChangeNotifier>.Instance).NotifyAsync(taskEvent);
    }
}
