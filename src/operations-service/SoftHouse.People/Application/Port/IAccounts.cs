using SoftHouse.People.Documents;

namespace SoftHouse.People.Application.Port;

/// <summary>The accounts people sign in with, at the identity provider. The database decides, the provider follows.</summary>
public interface IAccounts
{
    /// <summary>False when the host was given no way to change accounts; then nothing below is called.</summary>
    bool AreManaged { get; }

    /// <summary>
    /// Makes the account the same as the person, and opens one when there is none. Doing it again changes nothing. Of a
    /// blocked person the account is closed and the sessions end, also when the other values are refused.
    /// </summary>
    /// <exception cref="AccountRefusedException">The provider will not take these values, now or later.</exception>
    /// <exception cref="HttpRequestException">It could not be done now.</exception>
    Task SynchronizeAsync(Person person, CancellationToken ct);

    /// <summary>
    /// Sets a password that has to be changed at the next sign-in, and ends the sessions the person has.
    /// </summary>
    /// <returns>False when there is no account.</returns>
    /// <exception cref="HttpRequestException">It could not be done now.</exception>
    Task<bool> SetTemporaryPasswordAsync(Guid personId, string password, CancellationToken ct);
}

public sealed class AccountRefusedException(string message) : Exception(message);
