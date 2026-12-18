using System.ComponentModel;

namespace SoftHouse.Sales.Api.Endpoints.Clients.Maps;

/// <summary>A contact person as a form sends them, new or changed.</summary>
internal sealed record ContactRequest(
    [property: Description("First and last name, up to 200 characters.")] string? Name,
    [property: Description("Required when there is no phone number.")] string? Email = null,
    [property: Description("Of any country; required when there is no e-mail address.")]
        string? Phone = null
);
