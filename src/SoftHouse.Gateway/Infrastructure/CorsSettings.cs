namespace SoftHouse.Gateway.Infrastructure;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "frontend";

    /// <summary>Front ends allowed to call the API from a browser. Empty: no cross-origin calls at all.</summary>
    public string[] AllowedOrigins { get; set; } = [];
}
