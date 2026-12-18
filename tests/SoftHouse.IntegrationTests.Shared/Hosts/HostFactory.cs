using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SoftHouse.IntegrationTests.Shared.Hosts;

/// <summary>
/// A real host (its Program, Marten, Wolverine, auth) on a test database and the test broker. UseSetting, not an extra
/// configuration source: the host reads the broker settings before it is built.
/// </summary>
public class HostFactory<TEntryPoint>(
    string connectionString,
    TestInfrastructure infrastructure,
    string environment,
    IReadOnlyDictionary<string, string?>? settings = null
) : WebApplicationFactory<TEntryPoint>
    where TEntryPoint : class
{
    private const string SigningKey = "test-only-signing-key-0123456789-abcdef";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        // The test owns its database: let the host build its schema in any environment, Production included.
        builder.UseSetting("Database:ApplyChangesOnStartup", "true");
        builder.UseSetting("ConnectionStrings:Postgres", connectionString);
        builder.UseSetting("RabbitMq:Host", infrastructure.RabbitMqHost);
        builder.UseSetting("RabbitMq:Port", infrastructure.RabbitMqPort.ToString());
        builder.UseSetting("RabbitMq:Username", infrastructure.RabbitMqUser);
        builder.UseSetting("RabbitMq:Password", infrastructure.RabbitMqPassword);
        builder.UseSetting("RabbitMq:VirtualHost", "/");
        builder.UseSetting("Jwt:SigningKey", SigningKey);

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            builder.UseSetting(key, value);
    }
}

/// <summary>Sales.Api on database softhouse_sales of the test server.</summary>
public sealed class SalesHost(
    string connectionString,
    TestInfrastructure infrastructure,
    string environment,
    IReadOnlyDictionary<string, string?>? settings = null
) : HostFactory<SalesApiEntryPoint>(connectionString, infrastructure, environment, settings)
{
    public const string Database = "softhouse_sales";
}

/// <summary>Operations.Api (Delivery, Timesheets) on database softhouse_operations of the test server.</summary>
public sealed class OperationsHost(
    string connectionString,
    TestInfrastructure infrastructure,
    string environment,
    IReadOnlyDictionary<string, string?>? settings = null
) : HostFactory<OperationsApiEntryPoint>(connectionString, infrastructure, environment, settings)
{
    public const string Database = "softhouse_operations";
}
