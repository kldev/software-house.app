using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Model;

namespace SoftHouse.Gateway.Infrastructure;

public static class SetupErrors
{
    public static void AddGatewayProblemDetails(this IServiceCollection services) =>
        services.AddProblemDetails(options =>
            // The bare W3C trace id, like the hosts': the value a trace viewer searches by.
            options.CustomizeProblemDetails = context =>
            {
                if (Activity.Current is { } activity)
                    context.ProblemDetails.Extensions["traceId"] = activity.TraceId.ToString();
            }
        );

    /// <summary>
    /// A failure of the gateway itself - a host that does not answer (502, 503, 504), a path no route knows (404) -
    /// is ProblemDetails like every other error. An answer a host gave (its own 401, 404) passes through untouched.
    /// </summary>
    public static void UseGatewayErrors(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages(WriteGatewayProblemAsync);
    }

    private static async Task WriteGatewayProblemAsync(StatusCodeContext context)
    {
        var http = context.HttpContext;
        var proxied = http.Features.Get<IReverseProxyFeature>() is not null;
        var proxyError = http.Features.Get<IForwarderErrorFeature>();
        if (proxied && proxyError is null)
            return;

        var detail = proxyError is null
            ? "No service handles this path."
            : "The service behind this path did not answer. Try again in a moment.";

        await http
            .RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = { Status = http.Response.StatusCode, Detail = detail },
                }
            );
    }
}
