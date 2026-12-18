using System.Security.Cryptography;

namespace SoftHouse.People.Application.SetTemporaryPassword;

/// <summary>For a first sign-in, or when a password was forgotten.</summary>
public sealed record SetTemporaryPassword(Guid PersonId, Guid OrganizationId);

/// <param name="Password">Shown once and kept nowhere.</param>
public sealed record TemporaryPassword(string Password)
{
    // Without letters and digits that look alike: somebody will read it aloud or copy it by hand.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
    private const int Length = 16;

    public static TemporaryPassword Create() =>
        new(RandomNumberGenerator.GetString(Alphabet, Length));

    /// <summary>Without the password, for anything that ends up in a log.</summary>
    public override string ToString() => nameof(TemporaryPassword);
}
