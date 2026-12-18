using System.Security.Cryptography;
using System.Text;

namespace SoftHouse.SharedKernel.Identifiers;

/// <summary>
/// An id computed from a name: the same name always gives the same id, so a thing that must exist once needs no lookup
/// and cannot be created twice. Stored data depends on the rule - it can never change.
/// </summary>
public static class NamedGuid
{
    public static Guid From(string name)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(name)).AsSpan(0, 16);
        // Version 8 of RFC 9562: "made by the application's own rule".
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }
}
