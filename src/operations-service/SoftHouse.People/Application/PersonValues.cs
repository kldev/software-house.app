using SoftHouse.People.Domain.ValueObjects;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Validation;

namespace SoftHouse.People.Application;

/// <summary>What is known about a person, checked all at once.</summary>
public sealed record PersonValues(
    Guid Id,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles
)
{
    public const string IdRequiredMessage = "The id of the person is required.";
    public const string RolesRequiredMessage = "A person needs at least one role.";

    public static readonly string UnknownRoleMessage =
        $"Roles can only be: {string.Join(", ", SharedKernel.Security.Roles.All)}.";

    /// <exception cref="SharedKernel.Exceptions.ValidationException">With everything that is wrong.</exception>
    public static PersonValues Create(
        Guid id,
        string? displayName,
        string? email,
        IReadOnlyList<string>? roles
    )
    {
        var errors = new Errors();
        var known = (roles ?? []).Distinct().ToList();
        errors.Require(id != Guid.Empty, IdRequiredMessage);
        var name = errors.Take(PersonName.TryCreate(displayName));
        var address = errors.Take(EmailAddress.TryCreate(email));
        errors.Require(known.Count > 0, RolesRequiredMessage);
        errors.Require(known.All(SharedKernel.Security.Roles.All.Contains), UnknownRoleMessage);
        errors.ThrowIfAny();
        return new PersonValues(id, name.Value, address.Value, known);
    }
}
