using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.OpenApi;

namespace TaskManagement.Api;

/// <summary>
/// Sets up controllers, error responses and Swagger.
/// </summary>
internal static class ApiExtensions
{
    private const string SwaggerEnabledSetting = "Swagger:Enabled";

    /// <summary>
    /// Adds controllers whose error messages never repeat submitted values.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services
            .AddControllers(options =>
            {
                // The default messages contain the submitted value.
                var messages = options.ModelBindingMessageProvider;
                messages.SetAttemptedValueIsInvalidAccessor((_, field) => $"The value for {field} is not valid.");
                messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "The value is not valid.");
                messages.SetValueIsInvalidAccessor(_ => "The value is not valid.");

                // Names such as nameof(GetAsync) would otherwise lose their suffix.
                options.SuppressAsyncSuffixInActionNames = false;
            })
            .AddJsonOptions(options =>
            {
                options.AllowInputFormatterExceptionMessages = false;
                options.JsonSerializerOptions.Converters.Add(
                    new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
            });

        services.AddProblemDetails();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Task Management API",
                Version = "v1",
                Description = "Creates, reads, changes and deletes tasks.",
            });
            foreach (var assembly in new[] { Assembly.GetExecutingAssembly(), typeof(Domain.TaskItemStatus).Assembly })
            {
                options.IncludeXmlComments(assembly);
            }
        });
        return services;
    }

    /// <summary>
    /// Marks every response as not cacheable, because it may contain sensitive text.
    /// </summary>
    /// <param name="app">Application.</param>
    /// <returns>The same application.</returns>
    public static WebApplication UseNoStore(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            return next(context);
        });
        return app;
    }

    /// <summary>
    /// Serves the Swagger page if it is enabled in the configuration.
    /// </summary>
    /// <param name="app">Application.</param>
    /// <returns>The same application.</returns>
    public static WebApplication UseSwaggerIfEnabled(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>(SwaggerEnabledSetting))
        {
            app.UseSwagger();
            app.UseSwaggerUI(options => options.SwaggerEndpoint("v1/swagger.json", "Task Management API v1"));
        }

        return app;
    }
}
