using SoftHouse.Observability;

namespace SoftHouse.Gateway.Infrastructure;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "frontend";

    /// <summary>Front ends allowed to call the API from a browser. Empty: no cross-origin calls at all.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}

public static class SetupCors
{
    public static void AddGatewayCors(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var settings = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
            ?? new CorsSettings();
        services.AddCors(options =>
            options.AddPolicy(CorsSettings.PolicyName, policy =>
                policy
                    .WithOrigins(settings.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)
            )
        );
    }

    public static void UseGatewayCors(this WebApplication app) =>
        app.UseCors(CorsSettings.PolicyName);
}
