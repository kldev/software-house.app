namespace SoftHouse.People.Application.SetTemporaryPassword;

/// <summary>For a first sign-in, or when a password was forgotten.</summary>
public sealed record SetTemporaryPassword(Guid PersonId, Guid OrganizationId);

/// <param name="Password">Shown once and kept nowhere.</param>
public sealed record TemporaryPassword(string Password)
{
    /// <summary>Without the password, for anything that ends up in a log.</summary>
    public override string ToString() => nameof(TemporaryPassword);
}
