using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace SoftHouse.Observability;

/// <summary>
/// One id per request across the gateway and the host: taken from the caller's <c>X-Correlation-Id</c> or, when
/// there is none, the W3C trace id. The gateway sends it on to the host with the request (YARP forwards the header;
/// <c>traceparent</c> is propagated on its own); each process puts it in every log line of the request and returns it
/// to the caller.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string PropertyName = "CorrelationId";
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

        // Serilog's context, not an ILogger scope: the request line is written by Serilog itself and sees no scopes.
        using (LogContext.PushProperty(PropertyName, correlationId))
            await next(context);
    }
}

public static class SetupCorrelationId
{
    public static void UseCorrelationId(this WebApplication app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}
