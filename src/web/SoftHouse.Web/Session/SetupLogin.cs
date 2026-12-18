using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SoftHouse.Web.Features.SignIn;
using StackExchange.Redis;

namespace SoftHouse.Web.Session;

public static class SetupLogin
{
    public const string CookieName = "softhouse.session";

    /// <summary>
    /// Signing in at the identity provider (OpenID Connect, code flow with PKCE), and the session it leaves here: its
    /// id in a cookie, the tokens in Redis. Every page needs a signed-in person unless it says otherwise.
    /// </summary>
    public static void AddLogin(this IServiceCollection services)
    {
        services
            .AddOptions<LoginSettings>()
            .BindConfiguration(LoginSettings.SectionName)
            .Validate(
                LoginSettings.HasAuthority,
                "Login:Authority must be the absolute https address of the identity provider."
            )
            .Validate(LoginSettings.HasSecret, "Login:ClientSecret is required.")
            .Validate(LoginSettings.HasTimes, "The times in Login must be positive.")
            .ValidateOnStart();

        services.AddSingleton<IConnectionMultiplexer>(provider =>
        {
            var redis = ConfigurationOptions.Parse(
                provider.GetRequiredService<IConfiguration>().GetConnectionString("Redis")
                    ?? throw new InvalidOperationException("ConnectionStrings:Redis is required.")
            );
            // The web starts without Redis and connects when it is there.
            redis.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(redis);
        });
        services.AddSingleton<SessionStore>();
        services.AddSingleton<SessionTokens>();
        services.AddScoped<AuthenticationStateProvider, SessionWatch>();

        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.AccessDeniedPath = "/";
                options.SlidingExpiration = false;
            })
            .AddOpenIdConnect();
        services
            .AddOptions<CookieAuthenticationOptions>(
                CookieAuthenticationDefaults.AuthenticationScheme
            )
            .Configure<SessionStore, IOptions<LoginSettings>>(
                (cookie, store, login) =>
                {
                    cookie.SessionStore = store;
                    cookie.ExpireTimeSpan = login.Value.Lifetime;
                    cookie.Cookie.SecurePolicy = SecurePolicy(login.Value);
                }
            );
        services
            .AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure<IOptions<LoginSettings>>((oidc, login) => Configure(oidc, login.Value));

        services
            .AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    private static void Configure(OpenIdConnectOptions oidc, LoginSettings login)
    {
        oidc.Authority = login.Authority;
        oidc.RequireHttpsMetadata = login.RequireHttps;
        oidc.ClientId = login.ClientId;
        oidc.ClientSecret = login.ClientSecret;
        oidc.CallbackPath = SignInEndpoints.CallbackPath;
        oidc.SignedOutCallbackPath = SignInEndpoints.SignedOutCallbackPath;
        oidc.ResponseType = OpenIdConnectResponseType.Code;
        // The answer comes back as a link, not as a form of another site, so the cookies can stay Lax.
        oidc.ResponseMode = OpenIdConnectResponseMode.Query;
        foreach (var cookie in new[] { oidc.CorrelationCookie, oidc.NonceCookie })
        {
            cookie.SameSite = SameSiteMode.Lax;
            cookie.SecurePolicy = SecurePolicy(login);
        }

        oidc.SaveTokens = true;
        oidc.MapInboundClaims = false;
        oidc.TokenValidationParameters.NameClaimType = SessionClaims.Name;
        oidc.TokenValidationParameters.RoleClaimType = SessionClaims.Role;

        oidc.Events.OnRedirectToIdentityProvider = context =>
        {
            if (context.Properties.Items.ContainsKey(SignInEndpoints.AskAgain))
                context.ProtocolMessage.Prompt = OpenIdConnectPrompt.Login;
            return Task.CompletedTask;
        };
        // E.g. an old sign-in page opened from the history. A page with a way out instead of an error.
        oidc.Events.OnRemoteFailure = context =>
        {
            context
                .HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(SetupLogin))
                .LogWarning(context.Failure, "Signing in failed");
            context.Response.Redirect(SignInEndpoints.FailedPath);
            context.HandleResponse();
            return Task.CompletedTask;
        };
    }

    private static CookieSecurePolicy SecurePolicy(LoginSettings login) =>
        login.RequireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
}
