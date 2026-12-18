using System.Net;

namespace SoftHouse.Web.Common;

public sealed class WebSettings
{
    public const string SectionName = "Web";

    /// <summary>The only address this application calls.</summary>
    public string GatewayAddress { get; set; } = "";

    /// <summary>The zone people read and pick times in; the API speaks UTC.</summary>
    public string TimeZone { get; set; } = "";

    /// <summary>
    /// Networks of the proxy in front of the web, separated by commas, e.g. <c>172.16.0.0/12</c>. Only from them is
    /// <c>X-Forwarded-Proto</c> believed; it says that the browser came over HTTPS.
    /// </summary>
    // ReSharper disable once MemberCanBePrivate.Global - written by the configuration binder
    public string TrustedProxies { get; set; } = "";

    public static bool HasTrustedProxies(WebSettings settings) =>
        TrustedProxyNetworks(settings).All(network => IPNetwork.TryParse(network, out _));

    public static string[] TrustedProxyNetworks(WebSettings settings) =>
        settings.TrustedProxies.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

    public static bool HasGateway(WebSettings settings) =>
        Uri.TryCreate(settings.GatewayAddress, UriKind.Absolute, out var address)
        && address.Scheme is "http" or "https";

    public static bool HasTimeZone(WebSettings settings) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZone, out _);
}
