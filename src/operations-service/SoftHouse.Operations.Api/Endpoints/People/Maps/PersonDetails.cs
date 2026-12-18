using SoftHouse.People.Documents;

namespace SoftHouse.Operations.Api.Endpoints.People.Maps;

/// <summary>A person as their administrator sees them.</summary>
// ReSharper disable NotAccessedPositionalProperty.Global - read by the JSON serializer
internal sealed record PersonDetails(
    Guid Id,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles,
    AccountState Account,
    bool IsBlocked
)
{
    public static PersonDetails Of(Person person) =>
        new(
            person.Id,
            person.DisplayName,
            person.Email,
            person.Roles,
            person.Account,
            person.IsBlocked
        );
}
