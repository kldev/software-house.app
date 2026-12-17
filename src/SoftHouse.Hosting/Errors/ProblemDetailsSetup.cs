using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace SoftHouse.Hosting.Errors;

public static class ProblemDetailsSetup
{
    /// <summary><see cref="GlobalExceptionHandler"/> and the trace id on every ProblemDetails.</summary>
    public static void AddSoftHouseProblemDetails(this IServiceCollection services)
    {
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails(options =>
            // The bare W3C trace id (not Activity.Id nor TraceIdentifier): the value a trace viewer searches by,
            // so it can be pasted straight in.
            options.CustomizeProblemDetails = context =>
            {
                if (Activity.Current is { } activity)
                    context.ProblemDetails.Extensions["traceId"] = activity.TraceId.ToString();
            }
        );
    }
}
