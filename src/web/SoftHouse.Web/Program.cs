using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using SoftHouse.Observability;
using SoftHouse.Web.Api;
using SoftHouse.Web.Common;
using SoftHouse.Web.Components;
using SoftHouse.Web.Features.SignIn;

var builder = WebApplication.CreateBuilder(args);
{
    builder.AddObservability("web");
    builder
        .Services.AddOptions<WebSettings>()
        .BindConfiguration(WebSettings.SectionName)
        .Validate(WebSettings.HasGateway, "Web:GatewayAddress must be an absolute http(s) address.")
        .Validate(WebSettings.HasTimeZone, "Web:TimeZone must be a known time zone.")
        .ValidateOnStart();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<AppClock>();
    builder.Services.AddGatewayClients();

    builder.Services.AddRazorComponents().AddInteractiveServerComponents();
    builder.Services.AddCascadingAuthenticationState();
    builder
        .Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(options =>
        {
            options.Cookie.Name = "softhouse.session";
            options.LoginPath = SignInEndpoints.PagePath;
            options.AccessDeniedPath = "/";
            // The session ends with the token in it: there is nothing to renew it with.
            options.SlidingExpiration = false;
        });
    builder
        .Services.AddAuthorizationBuilder()
        .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    builder.Services.AddHealthChecks();
}

var app = builder.Build();
{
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
