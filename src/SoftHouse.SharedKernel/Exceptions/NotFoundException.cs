namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>
/// The thing does not exist, or the caller may not know it exists (another organization's) - a 404 either way.
/// </summary>
public sealed class NotFoundException(string message) : Exception(message)
{
    public NotFoundException(string what, Guid id)
        : this($"{what} {id} was not found.") { }
}
