using SoftHouse.Observability;
using SoftHouse.Web.Api;
using SoftHouse.Web.Common;
using SoftHouse.Web.Components;
using SoftHouse.Web.Features.SignIn;
using SoftHouse.Web.Session;

var builder = WebApplication.CreateBuilder(args);
{
    builder.AddObservability("web");
    builder
        .Services.AddOptions<WebSettings>()
        .BindConfiguration(WebSettings.SectionName)
        .Validate(WebSettings.HasGateway, "Web:GatewayAddress must be an absolute http(s) address.")
        .Validate(WebSettings.HasTimeZone, "Web:TimeZone must be a known time zone.")
        .Validate(
            WebSettings.HasTrustedProxies,
            "Web:TrustedProxies must be networks like 10.0.0.0/8, separated by commas."
        )
        .ValidateOnStart();
    builder.Services.AddTrustedProxies();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<AppClock>();
    builder.Services.AddGatewayClients();

    builder.Services.AddRazorComponents().AddInteractiveServerComponents();
    builder.Services.AddCascadingAuthenticationState();
    builder.Services.AddLogin();
    builder.Services.AddHealthChecks();
}

var app = builder.Build();
{
    // First: everything after it sees the address the browser used.
    app.UseForwardedHeaders();
    app.UseCorrelationId();
    app.UseRequestLogging();
    if (!app.Environment.IsDevelopment())
        app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseAntiforgery();

    app.MapHealthChecks("/health/live").AllowAnonymous();
    // Without asking the gateway: a page saying that the services are down is better than no page.
    app.MapHealthChecks("/health/ready").AllowAnonymous();
    app.MapStaticAssets().AllowAnonymous();
    app.MapSignIn();
    app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

    await app.RunAsync();
}

/// <summary>The entry point type for tests (<c>WebApplicationFactory&lt;WebEntryPoint&gt;</c>).</summary>
// ReSharper disable once ClassNeverInstantiated.Global - only names the assembly
public sealed class WebEntryPoint;
