using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskManagement.ServiceDefaults;

namespace TaskManagement.UnitTests;

[TestClass]
public sealed class FileLoggingTests
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"task-logs-{Guid.NewGuid():N}");

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task Enabled_WritesFileWithConfiguredLevels()
    {
        // act
        await LogAsync(enabled: true);

        // assert
        var content = await File.ReadAllTextAsync(Directory.GetFiles(_directory).Should().ContainSingle().Which);
        content.Should().Contain("important").And.NotContain("detail").And.NotContain("framework");
    }

    [TestMethod]
    public async Task Disabled_WritesNoFile()
    {
        // act
        await LogAsync(enabled: false);

        // assert
        Directory.Exists(_directory).Should().BeFalse();
    }

    private async Task LogAsync(bool enabled)
    {
        var builder = WebApplication.CreateBuilder(
        [
            $"--FileLogging:Enabled={enabled}",
            $"--FileLogging:Directory={_directory}",
            "--Logging:LogLevel:Default=Information",
            "--Logging:LogLevel:Framework=Warning",
        ]);
        builder.AddServiceDefaults("test");
        await using var app = builder.Build();
        var factory = app.Services.GetRequiredService<ILoggerFactory>();
        factory.CreateLogger("Service").LogInformation("important");
        factory.CreateLogger("Service").LogDebug("detail");
        factory.CreateLogger("Framework").LogInformation("framework");
    }
}
