namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>The thing changed under the caller, or already exists - a 409: read it again before trying.</summary>
public sealed class ConflictException(string message) : Exception(message);
