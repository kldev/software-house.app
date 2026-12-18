using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>Gives out the token the buttons of a page carry: here no circuit runs to draw the page.</summary>
internal sealed class AntiforgeryProbe : IStartupFilter
{
    public const string Path = "/test/antiforgery";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            next(app);
            app.Run(async context =>
            {
                if (context.Request.Path != Path)
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                var tokens = context
                    .RequestServices.GetRequiredService<IAntiforgery>()
                    .GetAndStoreTokens(context);
                await context.Response.WriteAsync(tokens.RequestToken!);
            });
        };
}
