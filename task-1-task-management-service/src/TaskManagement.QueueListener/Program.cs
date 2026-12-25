using TaskManagement.QueueListener;
using TaskManagement.ServiceDefaults;

// A web host is used only for the health endpoints.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("task-queue-listener", ["RabbitMQ.Client.Subscriber"]);
builder.Services.AddOptions<RabbitMqOptions>()
    .BindConfiguration(RabbitMqOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ITaskEventHandler, LoggingTaskEventHandler>();
builder.Services.AddSingleton<TaskEventProcessor>();
builder.Services.AddSingleton<ConsumerHealthCheck>();
builder.Services.AddHealthChecks().AddCheck<ConsumerHealthCheck>("broker", tags: [ServiceDefaultsExtensions.ReadyTag]);
builder.Services.AddHostedService<TaskEventConsumer>();

var app = builder.Build();

app.MapDefaultEndpoints();

await app.RunAsync();
