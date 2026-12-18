using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.People.Application.SetTemporaryPassword;

public static class SetTemporaryPasswordHandler
{
    public const string BlockedMessage =
        "This person is blocked. Unblock them before giving them a password.";
    public const string NoAccountMessage =
        "This person has no account yet. It is opened a moment after they are added.";
    public const string UnavailableMessage =
        "The identity provider does not answer. Try again in a moment.";

    public static async Task<TemporaryPassword> HandleAsync(
        SetTemporaryPassword command,
        IDocumentSession session,
        IAccounts accounts,
        CancellationToken ct
    )
    {
        var person = await PeopleAccess.PersonAsync(
            session,
            command.PersonId,
            command.OrganizationId,
            ct
        );
        PeopleAccess.AccountsAreManaged(accounts);
        if (person.IsBlocked)
            throw new BusinessRuleException(BlockedMessage);

        var password = TemporaryPassword.Create();
        try
        {
            if (!await accounts.SetTemporaryPasswordAsync(person.Id, password.Password, ct))
                throw new ConflictException(NoAccountMessage);
        }
        catch (Exception exception)
            when (exception is HttpRequestException
                || (exception is TaskCanceledException && !ct.IsCancellationRequested)
            )
        {
            throw new UnavailableException(UnavailableMessage, exception);
        }
        return password;
    }
}
