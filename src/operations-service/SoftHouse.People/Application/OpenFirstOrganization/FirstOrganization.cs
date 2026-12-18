using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Application.SetTemporaryPassword;
using SoftHouse.People.Documents;
using SoftHouse.People.Domain.ValueObjects;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Validation;

namespace SoftHouse.People.Application.OpenFirstOrganization;

/// <summary>
/// The first organization of a new installation and its administrator, who then adds everybody else. Not a message
/// handler: the DbMigrator calls it, where no messages are handled, so the account is opened here and now.
/// </summary>
public static class FirstOrganization
{
    /// <summary>
    /// Run again after a failure it goes on, also with other values: until the account is ready nobody can correct them in
    /// any other way.
    /// </summary>
    /// <returns>Null when the installation is in use already; then nothing was changed.</returns>
    /// <exception cref="SharedKernel.Exceptions.ValidationException">With everything that is wrong.</exception>
    /// <exception cref="AccountRefusedException">The provider will not take these values.</exception>
    /// <exception cref="HttpRequestException">The account could not be opened now.</exception>
    public static async Task<FirstAdministrator?> OpenAsync(
        IDocumentStore store,
        IAccounts accounts,
        string? organizationName,
        string? administratorName,
        string? administratorEmail,
        CancellationToken ct
    )
    {
        await using var session = store.LightweightSession();
        var organizations = await session.Query<Organization>().Take(2).ToListAsync(ct);
        var people = await session.Query<Person>().Take(2).ToListAsync(ct);
        if (
            organizations.Count > 1
            || people.Count > 1
            || people.Any(person => IsDone(person, accounts))
        )
            return null;

        var errors = new Errors();
        var name = errors.Take(OrganizationName.TryCreate(organizationName));
        errors.ThrowIfAny();
        var values = PersonValues.Create(
            people.SingleOrDefault()?.Id ?? Guid.CreateVersion7(),
            administratorName,
            administratorEmail,
            [Roles.OrganizationAdmin]
        );

        var organization = new Organization(
            organizations.SingleOrDefault()?.Id ?? Guid.CreateVersion7(),
            name.Value
        );
        var administrator = new Person(
            values.Id,
            organization.Id,
            values.DisplayName,
            values.Email,
            values.Roles,
            accounts.AreManaged ? AccountState.Pending : AccountState.External
        );
        session.Store(organization);
        session.Store(administrator);
        await session.SaveChangesAsync(ct);
        if (!accounts.AreManaged)
            return new FirstAdministrator(organization, administrator, null);

        await accounts.SynchronizeAsync(administrator, ct);
        var password = TemporaryPassword.Create();
        if (!await accounts.SetTemporaryPasswordAsync(administrator.Id, password.Password, ct))
            throw new HttpRequestException("The account is not there after it was opened.");

        // Last: until this is saved, the command can be run again for another password.
        administrator = administrator with { Account = AccountState.Ready };
        session.Store(administrator);
        await session.SaveChangesAsync(ct);
        return new FirstAdministrator(organization, administrator, password);
    }

    private static bool IsDone(Person person, IAccounts accounts) =>
        person.Account switch
        {
            AccountState.Ready => true,
            // Opened by somebody at the provider, unless the secret was only forgotten the first time.
            AccountState.External => !accounts.AreManaged,
            _ => false,
        };
}

/// <param name="Password">Null when somebody else opens the accounts.</param>
public sealed record FirstAdministrator(
    Organization Organization,
    Person Person,
    TemporaryPassword? Password
);
