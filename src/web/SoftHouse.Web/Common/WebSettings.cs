namespace SoftHouse.Web.Common;

public sealed class WebSettings
{
    public const string SectionName = "Web";

    /// <summary>The only address this application calls.</summary>
    public string GatewayAddress { get; set; } = "";

    /// <summary>The zone people read and pick times in; the API speaks UTC.</summary>
    public string TimeZone { get; set; } = "";

    public static bool HasGateway(WebSettings settings) =>
        Uri.TryCreate(settings.GatewayAddress, UriKind.Absolute, out var address)
        && address.Scheme is "http" or "https";

    public static bool HasTimeZone(WebSettings settings) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZone, out _);
}
