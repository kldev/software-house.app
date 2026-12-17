using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SoftHouse.Hosting.OpenApi;

public static class SetupApiDocs
{
    public static void AddAppOpenApi(this IServiceCollection services) => services.AddOpenApi();

    /// <summary>
    /// The OpenAPI document locally and in the compose stack, where Scalar in the gateway reads it - without a token,
    /// like the gateway does. Nowhere else: production keeps the API's surface unlisted.
    /// </summary>
    public static void MapApiDocs(this WebApplication app)
    {
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("docker"))
            app.MapOpenApi().AllowAnonymous();
    }
}
