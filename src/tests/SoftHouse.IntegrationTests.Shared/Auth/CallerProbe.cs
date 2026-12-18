using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using SoftHouse.Hosting.Auth;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Shared.Auth;

/// <summary>
/// Answers <c>.../test/caller</c> with who the host thinks is calling. It stands behind the host's whole pipeline, so a
/// request gets here only when the host itself has authenticated and let it in.
/// </summary>
public sealed class CallerProbe : IStartupFilter
{
    /// <summary>Put it under any prefix the gateway routes: <c>/api/sales/test/caller</c>.</summary>
    public const string Path = "/test/caller";

    private static readonly string[] AllRoles =
    [
        Roles.Sales,
        Roles.SalesManager,
        Roles.ProjectManager,
        Roles.Developer,
    ];

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            next(app);
            app.Use(
                async (context, skip) =>
                {
                    if (context.Request.Path.Value?.EndsWith(Path) != true)
                    {
                        await skip(context);
                        return;
                    }

                    var caller = AppUserAuthenticated.From(context.User);
                    await context.Response.WriteAsJsonAsync(
                        new Caller(
                            caller.User.Id,
                            caller.User.DisplayName,
                            caller.OrganizationId.Value,
                            [.. AllRoles.Where(context.User.IsInRole)]
                        )
                    );
                }
            );
        };

    public sealed record Caller(
        Guid Id,
        string Name,
        Guid OrganizationId,
        IReadOnlyList<string> Roles
    );
}
