using System.Text.Json;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.SharedKernel.Validation;

/// <summary>
/// Collects what every value object of a request has to say, so the caller gets all the messages in one 400:
/// <code>
/// var errors = new Errors();
/// var title = errors.Take(OpportunityTitle.TryCreate(command.Title), nameof(command.Title));
/// var note = errors.Take(Note.TryCreate(command.Note), nameof(command.Note));
/// errors.ThrowIfAny();
/// </code>
/// With the name of the field a form shows the message beside it. It is the name in the request, which the property of
/// the command shares; a part of a list is "Lines[0].Hours". Without a name the message is about the whole request.
/// </summary>
public sealed class Errors
{
    private readonly List<string> _messages = [];
    private readonly Dictionary<string, List<string>> _ofFields = [];

    public IReadOnlyCollection<string> Messages => _messages;

    /// <summary>
    /// The created value, or its error remembered. After an error the returned value is null: use it only below
    /// <see cref="ThrowIfAny"/>.
    /// </summary>
    public T Take<T>((T? Value, string? Error) result, string? field = null)
        where T : class
    {
        if (result.Error is not null)
            Add(result.Error, field);
        else if (result.Value is null)
            throw new InvalidOperationException(
                $"{typeof(T).Name} was created with neither a value nor an error."
            );

        return result.Value!;
    }

    /// <summary>A rule that no single value object can check.</summary>
    public void Require(bool condition, string message, string? field = null)
    {
        if (!condition)
            Add(message, field);
    }

    public void ThrowIfAny()
    {
        if (_messages.Count > 0)
            throw new ValidationException(
                [.. _messages],
                _ofFields.ToDictionary(
                    field => field.Key,
                    field => (IReadOnlyList<string>)field.Value
                )
            );
    }

    private void Add(string message, string? field)
    {
        _messages.Add(message);
        if (field is null)
            return;
        // As JSON writes it: "Lines[0].WorkType" is "lines[0].workType".
        var name = string.Join(
            '.',
            field.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName)
        );
        if (_ofFields.TryGetValue(name, out var messages))
            messages.Add(message);
        else
            _ofFields[name] = [message];
    }
}
