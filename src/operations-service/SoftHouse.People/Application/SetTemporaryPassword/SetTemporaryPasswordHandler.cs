using System.Security.Cryptography;
using Marten;
using SoftHouse.People.Application.Port;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.People.Application.SetTemporaryPassword;

public static class SetTemporaryPasswordHandler
{
    public const string NotManagedMessage =
        "Passwords are not set here: this system does not manage the accounts.";
    public const string NoAccountMessage =
        "This person has no account yet. It is opened a moment after they are added.";
    public const string UnavailableMessage =
        "The identity provider does not answer. Try again in a moment.";

    // Without letters and digits that look alike: somebody will read it aloud or copy it by hand.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
    private const int Length = 16;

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
        if (!accounts.AreManaged)
            throw new ConflictException(NotManagedMessage);

        var password = RandomNumberGenerator.GetString(Alphabet, Length);
        try
        {
            if (!await accounts.SetTemporaryPasswordAsync(person.Id, password, ct))
                throw new ConflictException(NoAccountMessage);
        }
        catch (Exception exception)
            when (exception is HttpRequestException
                || (exception is TaskCanceledException && !ct.IsCancellationRequested)
            )
        {
            throw new UnavailableException(UnavailableMessage, exception);
        }
        return new TemporaryPassword(password);
    }
}
