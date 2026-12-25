using TaskManagement.Api;
using TaskManagement.Application;
using TaskManagement.Infrastructure;
using TaskManagement.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("task-api", TaskManagement.Infrastructure.DependencyInjection.ActivitySourceNames);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApi();

var app = builder.Build();

app.UseNoStore();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwaggerIfEnabled();
app.MapControllers();
app.MapDefaultEndpoints();

await app.RunAsync();
