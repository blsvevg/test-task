using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Extensions.Logging;
using Serilog.Formatting.Compact;

namespace TaskManagement.ServiceDefaults;

/// <summary>
/// Sets up logging.
/// </summary>
internal static class LoggingExtensions
{
    /// <summary>
    /// Writes JSON to the console and, if enabled, to rolling files.
    /// </summary>
    /// <param name="builder">Application builder.</param>
    /// <param name="serviceName">Name of the service, used in file names.</param>
    public static void AddDefaultLogging(this IHostApplicationBuilder builder, string serviceName)
    {
        builder.Logging.ClearProviders();
        builder.Logging.Configure(options => options.ActivityTrackingOptions =
            ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId);
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.UseUtcTimestamp = true;
            options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
        });

        var fileLogging = builder.Configuration.GetSection(FileLoggingOptions.SectionName).Get<FileLoggingOptions>()
            ?? new FileLoggingOptions();
        if (!fileLogging.Enabled)
        {
            return;
        }

        Validator.ValidateObject(fileLogging, new ValidationContext(fileLogging), validateAllProperties: true);

        // Not AddSerilog(): that method switches off the log levels of the "Logging" configuration section.
        // Created by the container, so that it is disposed and the file is closed at shutdown.
        builder.Services.AddSingleton<ILoggerProvider>(_ =>
            new SerilogLoggerProvider(CreateFileLogger(fileLogging, serviceName), dispose: true));
    }

    private static Logger CreateFileLogger(FileLoggingOptions options, string serviceName) =>
        new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.File(
                new RenderedCompactJsonFormatter(),
                Path.Combine(options.Directory, $"{serviceName}-{Environment.MachineName}-.json"),
                rollingInterval: RollingInterval.Day,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: options.FileSizeLimitBytes,
                retainedFileCountLimit: options.RetainedFileCount)
            .CreateLogger();
}
