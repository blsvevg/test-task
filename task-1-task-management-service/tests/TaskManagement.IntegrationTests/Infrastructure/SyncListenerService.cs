using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using TaskManagement.SyncListener.Controllers;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// The synchronous listener.
/// </summary>
internal sealed class SyncListenerService(LogLevel logLevel = LogLevel.Information) : WebApplicationFactory<TaskEventsController>
{
    public LogCollector Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureLogging(logging => logging.CollectInto(Logs, logLevel));
    }
}
