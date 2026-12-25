using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskManagement.Api.Controllers;
using TaskManagement.Application.Abstractions;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// The task API with a real database. Without a virtual host, the broker is unreachable.
/// </summary>
internal sealed class ApiService(string connectionString, string? virtualHost = null, HttpMessageHandler? syncListener = null, LogLevel logLevel = LogLevel.Information)
    : WebApplicationFactory<TasksController>
{
    public LogCollector Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:TaskDatabase", connectionString);
        builder.UseSetting("RabbitMq:HostName", virtualHost is null ? "127.0.0.1" : Containers.RabbitMqHost);
        builder.UseSetting("RabbitMq:Port", virtualHost is null ? "1" : $"{Containers.RabbitMqPort}");
        builder.UseSetting("RabbitMq:VirtualHost", virtualHost ?? "/");
        builder.UseSetting("RabbitMq:UserName", Containers.RabbitMqUser);
        builder.UseSetting("RabbitMq:Password", Containers.RabbitMqPassword);
        builder.UseSetting("Outbox:PollingInterval", "00:00:00.100");
        builder.UseSetting("Outbox:MaxRetryDelay", "00:00:01");
        builder.UseSetting("SyncListener:BaseUrl", "http://127.0.0.1:1");
        builder.ConfigureLogging(logging => logging.CollectInto(Logs, logLevel));
        if (syncListener is not null)
        {
            builder.ConfigureTestServices(services =>
                services.AddHttpClient(nameof(ITaskChangeNotifier)).ConfigurePrimaryHttpMessageHandler(() => syncListener));
        }
    }
}
