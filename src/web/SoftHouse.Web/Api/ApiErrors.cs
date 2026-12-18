using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Serialization;
using OperationsModels = SoftHouse.ApiClient.Operations.Models;
using SalesModels = SoftHouse.ApiClient.Sales.Models;

namespace SoftHouse.Web.Api;

/// <summary>What to tell a person when a call failed. The API writes its refusals for people, so they are shown as is.</summary>
public static class ApiErrors
{
    public const string UnreachableMessage = "The service does not answer. Try again in a moment.";

    private const string UnexpectedMessage = "Something went wrong. Try again in a moment.";

    /// <summary>A failed call, as opposed to a bug in the page.</summary>
    public static bool IsFailedCall(Exception exception) =>
        exception is ApiException or HttpRequestException or TaskCanceledException;

    /// <summary>The API refuses the token although the session has one, e.g. after its provider got new keys.</summary>
    public static bool IsTokenRefused(Exception exception) =>
        exception is ApiException { ResponseStatusCode: StatusCodes.Status401Unauthorized };

    public static Refusal Describe(Exception exception) =>
        new(MessagesOf(exception), FieldsOf(exception));

    private static IReadOnlyList<string> MessagesOf(Exception exception) =>
        exception switch
        {
            SalesModels.BadRequestDetails refused => Messages(
                refused.ValidationErrors,
                refused.Detail
            ),
            OperationsModels.BadRequestDetails refused => Messages(
                refused.ValidationErrors,
                refused.Detail
            ),
            SalesModels.ProblemDetails problem => Messages(null, problem.Detail),
            OperationsModels.ProblemDetails problem => Messages(null, problem.Detail),
            ApiException { ResponseStatusCode: < 500 and not 0 } => [UnexpectedMessage],
            _ => [UnreachableMessage],
        };

    // The names are data, not a part of the contract, so Kiota leaves them as raw JSON.
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> FieldsOf(Exception exception)
    {
        var fields = exception switch
        {
            SalesModels.BadRequestDetails refused => refused.FieldErrors?.AdditionalData,
            OperationsModels.BadRequestDetails refused => refused.FieldErrors?.AdditionalData,
            _ => null,
        };
        return (fields ?? new Dictionary<string, object>())
            .Where(field => field.Value is UntypedArray)
            .ToDictionary(
                field => field.Key,
                IReadOnlyList<string> (field) =>
                    [
                        .. ((UntypedArray)field.Value)
                            .GetValue()
                            .OfType<UntypedString>()
                            .Select(message => message.GetValue())
                            .OfType<string>(),
                    ],
                StringComparer.OrdinalIgnoreCase
            );
    }

    private static IReadOnlyList<string> Messages(List<string>? fields, string? detail) =>
        fields is { Count: > 0 } ? fields
        : string.IsNullOrWhiteSpace(detail) ? [UnexpectedMessage]
        : [detail];
}
