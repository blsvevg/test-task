using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.OpenApi;
using TaskManagement.Contracts;
using TaskManagement.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("task-sync-listener");
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // Do not return parser messages, and read events the same way as they are written.
        options.AllowInputFormatterExceptionMessages = false;
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
    });
builder.Services.AddProblemDetails();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Synchronous Task Event Listener", Version = "v1" });
    options.IncludeXmlComments(Assembly.GetExecutingAssembly());
    options.IncludeXmlComments(typeof(TaskChangedEvent).Assembly);
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapDefaultEndpoints();

await app.RunAsync();
