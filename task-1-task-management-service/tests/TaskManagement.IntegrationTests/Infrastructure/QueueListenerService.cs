using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using TaskManagement.QueueListener;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// The queue listener with a real broker.
/// </summary>
internal sealed class QueueListenerService(string virtualHost, ITaskEventHandler? handler = null, LogLevel logLevel = LogLevel.Information)
    : WebApplicationFactory<LoggingTaskEventHandler>
{
    public LogCollector Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("RabbitMq:HostName", Containers.RabbitMqHost);
        builder.UseSetting("RabbitMq:Port", $"{Containers.RabbitMqPort}");
        builder.UseSetting("RabbitMq:VirtualHost", virtualHost);
        builder.UseSetting("RabbitMq:UserName", Containers.RabbitMqUser);
        builder.UseSetting("RabbitMq:Password", Containers.RabbitMqPassword);
        builder.UseSetting("RabbitMq:ReconnectDelay", "00:00:00.200");
        builder.ConfigureLogging(logging => logging.CollectInto(Logs, logLevel));
        if (handler is not null)
        {
            builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton(handler)));
        }
    }
}
