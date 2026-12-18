namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>
/// The request is well formed, but the thing's state does not allow it (accepting an old offer version, booking hours
/// on a closed project) - a 400.
/// </summary>
public sealed class BusinessRuleException(string message) : Exception(message);
