using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.SharedKernel.Identifiers;

/// <summary>
/// An id that cannot be mistaken for another kind of id. Each one is a <c>readonly record struct</c> with a private
/// constructor, <c>New()</c> and <c>From(Guid)</c>, and carries <see cref="TypedIdJsonConverter{TId}"/>. Commands and
/// events hold plain Guids; a handler converts them with <c>From</c>.
/// </summary>
public interface ITypedId<out TSelf>
    where TSelf : struct, ITypedId<TSelf>
{
    Guid Value { get; }

    static abstract TSelf From(Guid value);
}

public static class TypedId
{
    public static string EmptyMessage(string idName) => $"{idName} cannot be empty.";

    /// <summary>The guard of every <c>From</c>: an empty Guid is a field the caller left out, not an id.</summary>
    public static Guid NotEmpty(Guid value, string idName) =>
        value == Guid.Empty ? throw new InvalidValueException(EmptyMessage(idName)) : value;
}
