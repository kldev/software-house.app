using System.Diagnostics;

namespace SoftHouse.Gateway.Infrastructure;

/// <summary>
/// One id per request across the gateway and the host: taken from the caller's <c>X-Correlation-Id</c> or, when
/// there is none, the W3C trace id. It goes to the host with the request (YARP forwards the header; <c>traceparent</c>
/// is propagated on its own), back to the caller and into every log line of the request.
/// </summary>
public sealed class CorrelationIdMiddleware(
    RequestDelegate next,
    ILogger<CorrelationIdMiddleware> logger
)
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxLength = 128;

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var correlationId =
            !string.IsNullOrWhiteSpace(incoming) && incoming.Length <= MaxLength
                ? incoming
                : Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

        context.Request.Headers[HeaderName] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (
            logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId })
        )
            await next(context);
    }
}

public static class SetupCorrelationId
{
    public static void UseCorrelationId(this WebApplication app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}
