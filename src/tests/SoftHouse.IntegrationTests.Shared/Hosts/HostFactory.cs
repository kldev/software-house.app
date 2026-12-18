using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.IntegrationTests.Shared.Auth;

namespace SoftHouse.IntegrationTests.Shared.Hosts;

/// <summary>The key the gateway signs with and the hosts check with, in every test.</summary>
public static class TestSigningKey
{
    public const string Value = "test-only-signing-key-0123456789-abcdef";
}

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
        builder.UseSetting("Jwt:SigningKey", TestSigningKey.Value);

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(services =>
        {
            TestAuthHandler.AddTo(services);
            services.AddSingleton<IStartupFilter, CallerProbe>();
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
