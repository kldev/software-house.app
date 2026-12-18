using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using SoftHouse.People.Infrastructure.Keycloak;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Login;

/// <summary>Accounts opened and changed in the real Keycloak, with the client and the rights of the realm file.</summary>
[Collection(LoginCollection.Name)]
public sealed class AccountsTests(LoginInfrastructure infrastructure)
{
    private KeycloakAccounts Accounts => infrastructure.Accounts;

    [Fact]
    public async Task The_token_of_a_new_account_names_the_person_their_organization_and_roles()
    {
        var bob = Somebody("Bob van Example", Roles.Developer, Roles.Sales);

        await Accounts.SynchronizeAsync(bob, CancellationToken.None);
        // A message can come twice.
        await Accounts.SynchronizeAsync(bob, CancellationToken.None);
        Assert.True(
            await Accounts.SetTemporaryPasswordAsync(bob.Id, "first-one", CancellationToken.None)
        );

        // Right, but it only lets them choose their own.
        var (status, answer) = await SignInAsync(bob.Email, "first-one");
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("not fully set up", answer.GetProperty("error_description").GetString());

        await ChooseOwnPasswordAsync(bob.Id, "own-password");
        (status, answer) = await SignInAsync(bob.Email, "own-password");
        Assert.Equal(HttpStatusCode.OK, status);
        foreach (var kind in new[] { "access_token", "id_token" })
            Assert.Equal(bob.Id.ToString(), Read(answer, kind).Subject);
        var token = Read(answer, "access_token");
        Assert.Equal("Bob van Example", Claim(token, "name"));
        Assert.Equal(bob.OrganizationId.ToString(), Claim(token, "org"));
        Assert.Equal(bob.Roles.Order(), RolesIn(token));
    }

    [Fact]
    public async Task A_change_of_a_person_is_in_their_next_token()
    {
        var ann = Somebody("Ann Example", Roles.Developer, Roles.Sales);
        await Accounts.SynchronizeAsync(ann, CancellationToken.None);
        await ChooseOwnPasswordAsync(ann.Id, "own-password");

        var changed = ann with
        {
            DisplayName = "Ann",
            Email = $"new-{ann.Email}",
            Roles = [Roles.ProjectManager],
        };
        await Accounts.SynchronizeAsync(changed, CancellationToken.None);

        var (_, old) = await SignInAsync(ann.Email, "own-password");
        Assert.Equal("Invalid user credentials", old.GetProperty("error_description").GetString());
        var (status, answer) = await SignInAsync(changed.Email, "own-password");
        Assert.Equal(HttpStatusCode.OK, status);
        var token = Read(answer, "access_token");
        Assert.Equal((ann.Id.ToString(), "Ann"), (token.Subject, Claim(token, "name")));
        Assert.Equal([Roles.ProjectManager], RolesIn(token));
    }

    [Fact]
    public async Task An_address_of_another_account_is_refused()
    {
        var eve = Somebody("Eve Example", Roles.Developer) with
        {
            Email = "Mia.Manager@example.com",
        };

        await Assert.ThrowsAsync<AccountRefusedException>(() =>
            Accounts.SynchronizeAsync(eve, CancellationToken.None)
        );

        Assert.False(await Accounts.SetTemporaryPasswordAsync(eve.Id, "x", CancellationToken.None));
    }

    [Fact]
    public async Task A_blocked_person_cannot_sign_in_until_they_are_unblocked()
    {
        var bea = Somebody("Bea Example", Roles.Developer);
        await Accounts.SynchronizeAsync(bea, CancellationToken.None);
        await ChooseOwnPasswordAsync(bea.Id, "own-password");

        await Accounts.SynchronizeAsync(bea with { IsBlocked = true }, CancellationToken.None);
        var (status, answer) = await SignInAsync(bea.Email, "own-password");
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Account disabled", answer.GetProperty("error_description").GetString());

        await Accounts.SynchronizeAsync(bea, CancellationToken.None);
        (status, answer) = await SignInAsync(bea.Email, "own-password");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal([Roles.Developer], RolesIn(Read(answer, "access_token")));
    }

    [Fact]
    public async Task Blocking_closes_the_account_even_when_the_other_values_are_refused()
    {
        var eve = Somebody("Eve Example", Roles.Developer);
        await Accounts.SynchronizeAsync(eve, CancellationToken.None);
        await ChooseOwnPasswordAsync(eve.Id, "own-password");

        var blocked = eve with { Email = "mia.manager@example.com", IsBlocked = true };
        await Assert.ThrowsAsync<AccountRefusedException>(() =>
            Accounts.SynchronizeAsync(blocked, CancellationToken.None)
        );

        var (_, answer) = await SignInAsync(eve.Email, "own-password");
        Assert.Equal("Account disabled", answer.GetProperty("error_description").GetString());
    }

    [Fact]
    public async Task An_account_of_the_realm_file_is_found_and_keeps_its_name()
    {
        var tess = new Person(
            Guid.Parse("0f8b5a52-6c1e-4d7a-9b3e-2a1c5d7e9f06"),
            Guid.Parse("5d2e7c10-3b4f-4a86-9c1d-7e0f2a6b8c01"),
            "Tess Tester",
            "tess.tester@example.com",
            [Roles.Developer]
        );

        await Accounts.SynchronizeAsync(tess, CancellationToken.None);

        var (status, answer) = await SignInAsync("tess", LoginInfrastructure.Password);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(tess.Id.ToString(), Read(answer, "access_token").Subject);
    }

    [Fact]
    public async Task The_client_manages_users_and_nothing_else()
    {
        var token = await AccountsTokenAsync();

        Assert.Equal(HttpStatusCode.OK, (await AdminAsync(token, "users?max=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AdminAsync(token, "clients")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await AdminAsync(token, "roles/Developer")).StatusCode
        );
    }

    private static Person Somebody(string name, params string[] roles) =>
        new(Guid.CreateVersion7(), Guid.NewGuid(), name, $"{Guid.NewGuid():N}@example.com", roles);

    private static JwtSecurityToken Read(JsonElement answer, string kind) =>
        new JwtSecurityTokenHandler().ReadJwtToken(answer.GetProperty(kind).GetString());

    private static string Claim(JwtSecurityToken token, string type) =>
        token.Claims.Single(claim => claim.Type == type).Value;

    /// <summary>Without the ones Keycloak gives everybody.</summary>
    private static IEnumerable<string> RolesIn(JwtSecurityToken token) =>
        token
            .Claims.Where(claim => claim.Type == "role" && Roles.All.Contains(claim.Value))
            .Select(claim => claim.Value)
            .Order();

    private async Task<(HttpStatusCode Status, JsonElement Answer)> SignInAsync(
        string name,
        string password
    )
    {
        var response = await TokenAsync([
            new("grant_type", "password"),
            new("client_id", "softhouse-cli"),
            new("username", name),
            new("password", password),
            new("scope", "openid"),
        ]);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private async Task<string> AccountsTokenAsync()
    {
        var response = await TokenAsync([
            new("grant_type", "client_credentials"),
            new("client_id", "softhouse-accounts"),
            new("client_secret", LoginInfrastructure.AccountsClientSecret),
        ]);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>();
        return answer.GetProperty("access_token").GetString()!;
    }

    private Task<HttpResponseMessage> TokenAsync(IEnumerable<KeyValuePair<string, string>> form) =>
        infrastructure.Http.PostAsync(
            $"{infrastructure.Authority}/protocol/openid-connect/token",
            new FormUrlEncodedContent(form)
        );

    private Task<HttpResponseMessage> AdminAsync(
        string token,
        string path,
        HttpMethod? method = null,
        object? body = null
    )
    {
        var request = new HttpRequestMessage(
            method ?? HttpMethod.Get,
            $"{infrastructure.Authority.Replace("/realms/", "/admin/realms/")}/{path}"
        );
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return infrastructure.Http.SendAsync(request);
    }

    /// <summary>What the person does on Keycloak's page after the temporary one.</summary>
    private async Task ChooseOwnPasswordAsync(Guid personId, string password)
    {
        var token = await AccountsTokenAsync();
        var found = await (
            await AdminAsync(token, $"users?q=person_id:{personId}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var id = found[0].GetProperty("id").GetString();
        var response = await AdminAsync(
            token,
            $"users/{id}/reset-password",
            HttpMethod.Put,
            new
            {
                type = "password",
                value = password,
                temporary = false,
            }
        );
        response.EnsureSuccessStatusCode();
    }
}
