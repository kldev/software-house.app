using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SoftHouse.IntegrationTests.Shared.Hosts;

namespace SoftHouse.IntegrationTests.Gateway;

/// <summary>The real gateway (its Program, routes and transforms from appsettings.json) in front of given hosts.</summary>
public sealed class GatewayFactory(
    string salesAddress,
    string operationsAddress,
    bool tokenEndpointEnabled = true
) : WebApplicationFactory<GatewayEntryPoint>
{
    public const string SigningKey = TestSigningKey.Value;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // UseSetting, not an extra configuration source: the gateway reads some settings before it is built.
        builder.UseSetting("ReverseProxy:Clusters:sales:Destinations:main:Address", salesAddress);
        builder.UseSetting(
            "ReverseProxy:Clusters:operations:Destinations:main:Address",
            operationsAddress
        );
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("DemoUsers:TokenEndpointEnabled", tokenEndpointEnabled.ToString());
    }
}
