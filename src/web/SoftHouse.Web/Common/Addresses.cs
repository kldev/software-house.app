using Microsoft.AspNetCore.Components;

namespace SoftHouse.Web.Common;

/// <summary>Filters live in the address of the page, so they can be copied, bookmarked and reloaded.</summary>
public static class Addresses
{
    /// <summary>The address of this page with one filter changed and the others kept; blank takes the filter out.</summary>
    public static string With(this NavigationManager navigation, string parameter, string? value) =>
        navigation.ToBaseRelativePath(
            navigation.GetUriWithQueryParameter(
                parameter,
                string.IsNullOrWhiteSpace(value) ? null : value
            )
        );
}
