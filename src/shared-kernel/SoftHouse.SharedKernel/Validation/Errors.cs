using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.SharedKernel.Validation;

/// <summary>
/// Collects what every value object of a request has to say, so the caller gets all the messages in one 400:
/// <code>
/// var errors = new Errors();
/// var title = errors.Take(OpportunityTitle.TryCreate(command.Title));
/// var note = errors.Take(Note.TryCreate(command.Note));
/// errors.ThrowIfAny();
/// </code>
/// </summary>
public sealed class Errors
{
    private readonly List<string> _messages = [];

    public IReadOnlyCollection<string> Messages => _messages;

    /// <summary>
    /// The created value, or its error remembered. After an error the returned value is null: use it only below
    /// <see cref="ThrowIfAny"/>.
    /// </summary>
    public T Take<T>((T? Value, string? Error) result)
        where T : class
    {
        if (result.Error is not null)
            _messages.Add(result.Error);
        else if (result.Value is null)
            throw new InvalidOperationException(
                $"{typeof(T).Name} was created with neither a value nor an error."
            );

        return result.Value!;
    }

    /// <summary>A rule over several fields, which no single value object can check.</summary>
    public void Require(bool condition, string message)
    {
        if (!condition)
            _messages.Add(message);
    }

    public void ThrowIfAny()
    {
        if (_messages.Count > 0)
            throw new ValidationException([.. _messages]);
    }
}
