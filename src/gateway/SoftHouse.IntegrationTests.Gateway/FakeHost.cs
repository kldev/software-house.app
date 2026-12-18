using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Gateway;

/// <summary>
/// A stand-in for Sales.Api or Operations.Api on a real port: the hosts' own token checks (Hosting's
/// AddJwtAuthentication), and endpoints that echo what reached them. No database, no broker.
/// </summary>
public sealed class FakeHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FakeHost(WebApplication app, string address)
    {
        _app = app;
        Address = address;
    }

    public string Address { get; }

    public static async Task<FakeHost> StartAsync(string name)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Testing" }
        );
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Jwt:Authority"] = TestIdentityProvider.Issuer }
        );
        builder.Services.AddGlobalExceptionHandler();
        builder.Services.AddJwtAuthentication();
        TestIdentityProvider.Trust(builder.Services);

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/health/ready", () => "Healthy").AllowAnonymous();
        app.MapGet("/openapi/v1.json", (HttpRequest request) =>
                new { service = name, host = request.Host.Value }
            )
            .AllowAnonymous();
        app.MapGet("/api/{**rest}", (HttpRequest request) =>
                new
                {
                    service = name,
                    path = request.Path.Value,
                    authorization = request.Headers.Authorization.ToString(),
                    traceparent = request.Headers["traceparent"].ToString(),
                    correlationId = request.Headers["X-Correlation-Id"].ToString(),
                }
            )
            .AllowAnonymous();
        app.MapGet("/api/sales/me", (ClaimsPrincipal user) =>
            new
            {
                id = user.FindFirstValue(TokenClaims.UserId),
                organizationId = AppUserAuthenticated.From(user).OrganizationId,
                name = user.Identity?.Name,
                roles = user.FindAll(TokenClaims.Role).Select(c => c.Value),
            }
        );
        app.MapGet("/api/sales/managers-only", () => "ok")
            .RequireAuthorization(policy => policy.RequireRole(Roles.SalesManager));

        await app.StartAsync();
        var address = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        return new FakeHost(app, address);
    }

    /// <summary>An address nothing listens on: a host that is down.</summary>
    public static string UnusedAddress()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return $"http://127.0.0.1:{port}";
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
