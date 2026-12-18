namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>
/// The request breaks one or more rules of its own fields - a 400 with every message at once, so the caller can
/// fix them all in one go.
/// </summary>
public class ValidationException(IReadOnlyCollection<string> errors)
    : Exception(string.Join(Environment.NewLine, errors))
{
    public ValidationException(string error)
        : this([error]) { }

    /// <summary>The same messages keyed by the field they belong to, for a form that names its fields.</summary>
    public ValidationException(IReadOnlyDictionary<string, IReadOnlyList<string>> fieldErrors)
        : this([.. fieldErrors.Values.SelectMany(messages => messages)]) =>
        FieldErrors = fieldErrors;

    /// <summary>Every message, and those of them that belong to a field once more under its name.</summary>
    public ValidationException(
        IReadOnlyCollection<string> errors,
        IReadOnlyDictionary<string, IReadOnlyList<string>> fieldErrors
    )
        : this(errors) => FieldErrors = fieldErrors;

    public IReadOnlyCollection<string> Errors { get; } = errors;

    public IReadOnlyDictionary<string, IReadOnlyList<string>>? FieldErrors { get; }
}
