using System.Diagnostics;
using JasperFx;
using JasperFx.Events;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.Hosting.Errors;

/// <summary>
/// Every exception that leaves an endpoint becomes ProblemDetails with the status the caller can act on. Expected
/// outcomes (a rule, a missing thing, a conflict) are answered without an error in the log; only the unexpected is
/// logged as an error, with the trace id the response also carries.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger
) : IExceptionHandler
{
    /// <summary>
    /// Whether the reader of the response is the person who can fix it. Locally a 500 says what went wrong; anywhere
    /// else it says nothing - an exception message names internal types and a stack trace the source tree.
    /// </summary>
    public const string ConcurrentChangeMessage =
        "The record was changed by someone else at the same time. Read it again and retry.";

    private bool ShowsInternals =>
        environment.IsDevelopment() || environment.IsEnvironment("docker");

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        if (exception is ValidationException validation)
            return await WriteAsync(httpContext, BadRequestDetails.From(validation), exception);

        var (status, title, detail) = Describe(exception);

        if (status >= StatusCodes.Status500InternalServerError)
            logger.LogError(
                exception,
                "Unhandled exception. TraceId: {TraceId}",
                Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier
            );

        var details = new ProblemDetails
        {
            Status = status,
            Type = exception.GetType().Name,
            Title = title,
            Detail = detail,
        };

        if (ShowsInternals && status >= StatusCodes.Status500InternalServerError)
            details.Extensions["exception"] = exception.ToString();

        return await WriteAsync(httpContext, details, exception);
    }

    private (int Status, string Title, string Detail) Describe(Exception exception) =>
        exception switch
        {
            InvalidValueException => (
                StatusCodes.Status400BadRequest,
                "Invalid value",
                exception.Message
            ),
            BusinessRuleException => (
                StatusCodes.Status400BadRequest,
                "Business rule",
                exception.Message
            ),
            ArgumentException => (
                StatusCodes.Status400BadRequest,
                "Invalid argument",
                exception.Message
            ),
            // Unreadable body or a route value of the wrong type.
            BadHttpRequestException => (
                StatusCodes.Status400BadRequest,
                "Invalid request",
                exception.Message
            ),
            AuthorizationException => (
                StatusCodes.Status401Unauthorized,
                "Authentication failed",
                exception.Message
            ),
            OrganizationAccessDeniedException => (
                StatusCodes.Status403Forbidden,
                OrganizationAccessDeniedException.ProblemTitle,
                exception.Message
            ),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden", exception.Message),
            NotFoundException => (StatusCodes.Status404NotFound, "Not found", exception.Message),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict", exception.Message),
            // Two writers on one stream: the loser's version check failed or it could not lock the stream in time.
            // Nothing was saved. Marten's message names internal types, so only a local reader sees it.
            ConcurrencyException or StreamLockedException => (
                StatusCodes.Status409Conflict,
                "Conflict",
                ShowsInternals ? exception.Message : ConcurrentChangeMessage
            ),
            DocumentAlreadyExistsException document => (
                StatusCodes.Status409Conflict,
                "Already exists",
                $"{document.DocumentType.Name} already exists."
            ),
            UnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                "Unavailable",
                exception.Message
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal server error",
                ShowsInternals ? exception.Message : "An unexpected error occurred."
            ),
        };

    private async ValueTask<bool> WriteAsync(
        HttpContext context,
        ProblemDetails details,
        Exception exception
    )
    {
        context.Response.StatusCode = details.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = details,
                Exception = exception,
            }
        );
    }
}
