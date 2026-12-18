using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SoftHouse.Web.Tests;

/// <summary>A stand-in for the gateway on a real port: one demo user, whose token is <see cref="Token"/>.</summary>
public sealed class FakeGateway : IAsyncDisposable
{
    public const string Token = "token-of-ann";

    private static readonly object Ann = new
    {
        id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        userName = "ann",
        displayName = "Ann Example",
        email = "ann@example.com",
        roles = new[] { "Sales" },
        organizationId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        organizationName = "Example",
    };

    private readonly WebApplication _app;

    private FakeGateway(WebApplication app) => _app = app;

    public string Address =>
        _app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();

    public static async Task<FakeGateway> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.MapGet("/api/auth/demo-users", () => new[] { Ann });
        app.MapPost("/api/auth/token", (TokenRequest request) =>
            request.UserName == "ann"
                ? Results.Ok(
                    new
                    {
                        accessToken = Token,
                        tokenType = "Bearer",
                        expiresIn = 3600,
                        user = Ann,
                    }
                )
                : Results.Problem("No such user.", statusCode: 404)
        );
        await app.StartAsync();
        return new FakeGateway(app);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    // ReSharper disable once ClassNeverInstantiated.Local - created by the JSON deserializer
    private sealed record TokenRequest(string UserName);
}
