using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.Hosting.Auth;
using SoftHouse.Hosting.Errors;
using SoftHouse.Seed.Users;
using SoftHouse.SharedKernel.Snapshots;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>The accounts of Keycloak's realm file against what the hosts know about the same people.</summary>
[Collection(LoginCollection.Name)]
public sealed class RealmTests(LoginInfrastructure infrastructure)
{
    public static readonly string[] Accounts =
    [
        "sam",
        "sky",
        "mia",
        "pat",
        "dev",
        "tess",
        "oli",
        "ada",
    ];

    [Fact]
    public async Task Every_account_is_a_person_the_hosts_know_with_the_same_roles_and_organization()
    {
        await using var host = await StartHostAsync();
        var catalogue = host.Services.GetRequiredService<IUserSnapshotRepository>();
        var seen = new HashSet<Guid>();

        foreach (var account in Accounts)
        {
            var response = await CallAsync(host, await TokenAsync(account, "access_token"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var caller = (await response.Content.ReadFromJsonAsync<AppUserAuthenticated>())!;
            var known = await catalogue.GetUserAsync(
                caller.User.Id,
                caller.OrganizationId,
                CancellationToken.None
            );
            Assert.NotNull(known);
            Assert.Equal(known.DisplayName, caller.User.DisplayName);
            Assert.Equal(known.Roles.Order(), caller.Roles.Order());
            seen.Add(caller.User.Id);
        }

        var everybody = host
            .Services.GetRequiredService<IConfiguration>()
            .GetSection("DemoUsers:Users")
            .GetChildren()
            .Select(user => Guid.Parse(user["Id"]!));
        Assert.Equal(everybody.Order(), seen.Order());
    }

    [Fact]
    public async Task The_id_token_does_not_open_the_api()
    {
        await using var host = await StartHostAsync();

        var response = await CallAsync(host, await TokenAsync("mia", "id_token"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<WebApplication> StartHostAsync()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Testing" }
        );
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Authority"] = infrastructure.Authority,
                ["Jwt:RequireHttps"] = "false",
            }
        );
        builder.Services.AddGlobalExceptionHandler();
        builder.Services.AddJwtAuthentication();
        builder.Services.AddUserCatalogue(builder.Configuration);

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/caller", AppUserAuthenticated.From);
        await app.StartAsync();
        return app;
    }

    private static Task<HttpResponseMessage> CallAsync(WebApplication host, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/caller");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return host.GetTestClient().SendAsync(request);
    }

    private async Task<string> TokenAsync(string account, string kind)
    {
        var response = await infrastructure.Http.PostAsync(
            $"{infrastructure.Authority}/protocol/openid-connect/token",
            new FormUrlEncodedContent([
                new("grant_type", "password"),
                new("client_id", "softhouse-cli"),
                new("username", account),
                new("password", LoginInfrastructure.Password),
                new("scope", "openid"),
            ])
        );
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty(kind).GetString()!;
    }
}
