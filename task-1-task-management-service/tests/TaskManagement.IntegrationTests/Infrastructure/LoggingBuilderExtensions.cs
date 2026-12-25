using Microsoft.Extensions.Logging;

namespace TaskManagement.IntegrationTests.Infrastructure;

internal static class LoggingBuilderExtensions
{
    public static void CollectInto(this ILoggingBuilder logging, LogCollector collector, LogLevel level)
    {
        logging.AddProvider(collector);
        if (level < LogLevel.Information)
        {
            // Overrides the levels from appsettings.json for this provider only.
            foreach (var category in new[] { "", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "System.Net.Http.HttpClient", "Polly" })
            {
                logging.AddFilter<LogCollector>(category, level);
            }
        }
    }
}
