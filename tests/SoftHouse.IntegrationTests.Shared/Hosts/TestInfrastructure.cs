using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace SoftHouse.IntegrationTests.Shared.Hosts;

/// <summary>
/// One PostgreSQL and one RabbitMQ for a test class, the same images as the compose stack. Each host gets its own
/// database in the one server, like softhouse_sales and softhouse_operations locally.
/// </summary>
public sealed class TestInfrastructure : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder(
        "rabbitmq:4-management-alpine"
    ).Build();

    public string RabbitMqHost => _rabbitMq.Hostname;

    public int RabbitMqPort => _rabbitMq.GetMappedPublicPort(5672);

    public string RabbitMqUser => RabbitMqBuilder.DefaultUsername;

    public string RabbitMqPassword => RabbitMqBuilder.DefaultPassword;

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }

    /// <summary>A new empty database; the connection string to it.</summary>
    public async Task<string> CreateDatabaseAsync(string name)
    {
        await using var dataSource = NpgsqlDataSource.Create(_postgres.GetConnectionString());
        await using var command = dataSource.CreateCommand($"CREATE DATABASE \"{name}\"");
        await command.ExecuteNonQueryAsync();
        return new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Database = name,
        }.ConnectionString;
    }
}
