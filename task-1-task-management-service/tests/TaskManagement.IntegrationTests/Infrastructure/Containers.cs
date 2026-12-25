using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using TaskManagement.Application.Persistence;
using TaskManagement.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace TaskManagement.IntegrationTests.Infrastructure;

/// <summary>
/// Starts PostgreSQL and RabbitMQ once for all tests. Every test gets its own database and virtual host.
/// </summary>
[TestClass]
public static class Containers
{
    public const string RabbitMqUser = "tests";
    public const string RabbitMqPassword = "testsPassword";
    private const string TemplateDatabase = "task_template";

    // Keep these versions equal to docker-compose.yml.
    private static readonly PostgreSqlContainer Postgres = new PostgreSqlBuilder("postgres:17.12-alpine")
        .WithCommand("-c", "max_connections=400")
        .Build();

    private static readonly RabbitMqContainer RabbitMq = new RabbitMqBuilder("rabbitmq:4.3.9-management-alpine")
        .WithUsername(RabbitMqUser)
        .WithPassword(RabbitMqPassword)
        .Build();

    private static readonly SemaphoreSlim DatabaseGate = new(1, 1);

    public static string RabbitMqHost => RabbitMq.Hostname;

    public static int RabbitMqPort => RabbitMq.GetMappedPublicPort(5672);

    [AssemblyInitialize]
    public static async Task StartAsync(TestContext context)
    {
        await Task.WhenAll(Postgres.StartAsync(context.CancellationToken), RabbitMq.StartAsync(context.CancellationToken));

        // Runs the real migrations. The databases of the tests are copies of the result.
        await ExecuteAsync($"CREATE DATABASE {TemplateDatabase}");
        await using var dbContext = CreateDbContext(ConnectionStringFor(TemplateDatabase, pooling: false));
        await dbContext.Database.MigrateAsync(context.CancellationToken);
    }

    [AssemblyCleanup]
    public static async Task StopAsync()
    {
        await Postgres.DisposeAsync();
        await RabbitMq.DisposeAsync();
    }

    public static async Task<string> CreateDatabaseAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await DatabaseGate.WaitAsync();
        try
        {
            await ExecuteAsync($"CREATE DATABASE {name} TEMPLATE {TemplateDatabase}");
        }
        finally
        {
            DatabaseGate.Release();
        }

        return ConnectionStringFor(name, pooling: true);
    }

    public static async Task<string> CreateVirtualHostAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await RabbitMqCtlAsync("add_vhost", name);
        await RabbitMqCtlAsync("set_permissions", "-p", name, RabbitMqUser, ".*", ".*", ".*");
        return name;
    }

    internal static TaskManagementDbContext CreateDbContext(string connectionString, params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<TaskManagementDbContext>();
        options.UseTaskDatabase(connectionString).AddInterceptors(interceptors);
        return new TaskManagementDbContext(options.Options);
    }

    private static string ConnectionStringFor(string database, bool pooling) =>
        new NpgsqlConnectionStringBuilder(Postgres.GetConnectionString()) { Database = database, Pooling = pooling }.ConnectionString;

    private static async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task RabbitMqCtlAsync(params string[] arguments)
    {
        var result = await RabbitMq.ExecAsync(["rabbitmqctl", .. arguments]);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"rabbitmqctl failed: {result.Stderr}");
        }
    }
}
