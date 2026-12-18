using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.Seed;

namespace SoftHouse.IntegrationTests.Shared.Hosts;

/// <summary>
/// A real host (its Program, Marten, Wolverine, auth) on a test database and the test broker. UseSetting, not an extra
/// configuration source: the host reads the broker settings before it is built.
/// </summary>
public class HostFactory<TEntryPoint>(
    string connectionString,
    TestInfrastructure infrastructure,
    string environment,
    IReadOnlyDictionary<string, string?>? settings = null,
    Action<IServiceCollection>? configureServices = null
) : WebApplicationFactory<TEntryPoint>
    where TEntryPoint : class
{
    /// <summary>A client signed in as this user, without a token (<see cref="TestAuthHandler"/>).</summary>
    public HttpClient CreateClientFor(TestUser user)
    {
        var client = CreateClient();
        TestAuthHandler.SignIn(client, user);
        return client;
    }

    /// <summary>Starts the host on a real local port, for a gateway to call; its address.</summary>
    public string StartOnPort()
    {
        UseKestrel(0);
        StartServer();
        return Services
            .GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.First();
    }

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
        builder.UseSetting("Jwt:Authority", TestIdentityProvider.Issuer);

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(services =>
        {
            TestAuthHandler.AddTo(services);
            TestIdentityProvider.Trust(services);
            services.AddSingleton<IStartupFilter, CallerProbe>();
            configureServices?.Invoke(services);
        });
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

/// <summary>Operations.Api (People, Delivery, Timesheets) on database softhouse_operations of the test server.</summary>
public sealed class OperationsHost(
    string connectionString,
    TestInfrastructure infrastructure,
    string environment,
    IReadOnlyDictionary<string, string?>? settings = null,
    Action<IServiceCollection>? configureServices = null
)
    : HostFactory<OperationsApiEntryPoint>(
        connectionString,
        infrastructure,
        environment,
        settings,
        configureServices
    )
{
    public const string Database = "softhouse_operations";

    /// <summary>The people of <c>demo-users.json</c> are in the database: a project needs somebody to work on it.</summary>
    public static readonly IReadOnlyDictionary<string, string?> WithDemoPeople = new Dictionary<
        string,
        string?
    >
    {
        [SeedSetup.EnabledKey] = "true",
    };
}
