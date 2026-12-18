namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>Another system this request needs does not answer - a 503: the same request may work later.</summary>
public sealed class UnavailableException(string message, Exception cause)
    : Exception(message, cause);
