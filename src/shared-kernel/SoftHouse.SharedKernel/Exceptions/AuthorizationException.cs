namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>The caller is not who the request needs (no user in the token) - a 401.</summary>
public sealed class AuthorizationException(string message) : Exception(message);
