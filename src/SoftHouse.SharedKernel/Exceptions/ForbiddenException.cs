namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>
/// The caller can see the thing but may not do this to it (a salesperson changing someone else's opportunity) - a
/// 403. A thing the caller may not see is a <see cref="NotFoundException"/> instead.
/// </summary>
public sealed class ForbiddenException(string message) : Exception(message);
