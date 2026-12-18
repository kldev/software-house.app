using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Hosting.Errors;

/// <summary>
/// A 400 for invalid fields: ProblemDetails with every message in <see cref="ValidationErrors"/> and, for a form
/// that names its fields, the same messages in <see cref="FieldErrors"/>. One shape for the handler's answer and the
/// OpenAPI document (<see cref="EndpointErrors.ProducesStandardErrors"/>).
/// </summary>
public sealed class BadRequestDetails : ProblemDetails
{
    public const string ValidationTitle = "Validation failed";

    [JsonConstructor]
    public BadRequestDetails(IReadOnlyCollection<string> validationErrors)
    {
        ValidationErrors = validationErrors;
        Status = StatusCodes.Status400BadRequest;
        Title = ValidationTitle;
    }

    public IReadOnlyCollection<string> ValidationErrors { get; }

    /// <summary>Absent unless the exception named the fields, so a client that does not use it sees nothing new.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, IReadOnlyList<string>>? FieldErrors { get; init; }

    public static BadRequestDetails From(ValidationException exception) =>
        new(exception.Errors)
        {
            Type = nameof(ValidationException),
            Detail = "The request contains invalid fields.",
            FieldErrors = exception.FieldErrors is { Count: > 0 } ? exception.FieldErrors : null,
        };
}
