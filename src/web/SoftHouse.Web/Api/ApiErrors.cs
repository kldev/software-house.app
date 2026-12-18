using Microsoft.Kiota.Abstractions;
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

    public static bool IsSignedOut(Exception exception) =>
        exception is ApiException { ResponseStatusCode: StatusCodes.Status401Unauthorized };

    public static bool IsNotFound(Exception exception) =>
        exception is ApiException { ResponseStatusCode: StatusCodes.Status404NotFound };

    public static IReadOnlyList<string> Describe(Exception exception) =>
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

    private static IReadOnlyList<string> Messages(List<string>? fields, string? detail) =>
        fields is { Count: > 0 } ? fields
        : string.IsNullOrWhiteSpace(detail) ? [UnexpectedMessage]
        : [detail];
}
