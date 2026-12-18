using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.People.Infrastructure.Keycloak;

/// <summary>
/// Keycloak's Admin REST API, with the one right to manage users. Keycloak gives every account an id of its own and
/// ignores ours, so ours is the attribute <c>person_id</c>, which the realm sends as <c>sub</c>.
/// Public because Wolverine's generated code, in another assembly, uses it.
/// </summary>
public sealed class KeycloakAccounts(
    IHttpClientFactory clients,
    IOptions<AccountsSettings> settings
) : IAccounts
{
    public const string HttpClientName = "keycloak-accounts";
    internal const string Realms = "/realms/";

    private const string PersonId = "person_id";
    private const string OrganizationId = "organization_id";

    private AccountsSettings Settings => settings.Value;

    private string Realm => Settings.Authority.TrimEnd('/');

    private string Admin => Realm.Replace(Realms, "/admin" + Realms, StringComparison.Ordinal);

    public bool AreManaged => Settings.AreManaged;

    public async Task SynchronizeAsync(Person person, CancellationToken ct)
    {
        using var http = await SignInAsync(ct);
        var account = await FindAsync(http, person.Id, ct);
        if (account is null)
        {
            await WriteAsync(http, HttpMethod.Post, "users", NewAccountOf(person), ct);
            account = await FindAsync(http, person.Id, ct)
                ?? throw new HttpRequestException("Keycloak does not find the account it opened.");
        }
        else
        {
            if (person.IsBlocked)
                await CloseAsync(http, account, ct);
            await WriteAsync(
                http,
                HttpMethod.Put,
                $"users/{account.Id}",
                Changed(account, person),
                ct
            );
        }

        await SetRolesAsync(http, account.Id!, person.Roles, ct);
    }

    public async Task<bool> SetTemporaryPasswordAsync(
        Guid personId,
        string password,
        CancellationToken ct
    )
    {
        using var http = await SignInAsync(ct);
        if (await FindAsync(http, personId, ct) is not { } account)
            return false;

        using var changed = await http.PutAsJsonAsync(
            $"{Admin}/users/{account.Id}/reset-password",
            new
            {
                type = "password",
                value = password,
                temporary = true,
            },
            ct
        );
        changed.EnsureSuccessStatusCode();
        await EndSessionsAsync(http, account, ct);
        return true;
    }

    /// <summary>Alone and before anything else: an e-mail that Keycloak refuses must not keep the account open.</summary>
    private async Task CloseAsync(HttpClient http, Account account, CancellationToken ct)
    {
        await WriteAsync(
            http,
            HttpMethod.Put,
            $"users/{account.Id}",
            account with
            {
                Enabled = false,
            },
            ct
        );
        await EndSessionsAsync(http, account, ct);
    }

    private async Task EndSessionsAsync(HttpClient http, Account account, CancellationToken ct)
    {
        using var ended = await http.PostAsync($"{Admin}/users/{account.Id}/logout", null, ct);
        ended.EnsureSuccessStatusCode();
    }

    /// <summary>A token for every use: people are changed rarely, and an old one would have to be noticed.</summary>
    private async Task<HttpClient> SignInAsync(CancellationToken ct)
    {
        var http = clients.CreateClient(HttpClientName);
        using var response = await http.PostAsync(
            $"{Realm}/protocol/openid-connect/token",
            new FormUrlEncodedContent([
                new("grant_type", "client_credentials"),
                new("client_id", Settings.ClientId),
                new("client_secret", Settings.ClientSecret),
            ]),
            ct
        );
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<Token>(ct);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token!.AccessToken
        );
        return http;
    }

    /// <summary>By our id, or by Keycloak's own: the accounts of the realm file have the same one.</summary>
    private async Task<Account?> FindAsync(HttpClient http, Guid personId, CancellationToken ct)
    {
        var found = await http.GetFromJsonAsync<Account[]>(
            $"{Admin}/users?q={PersonId}:{personId}&briefRepresentation=false",
            ct
        );
        var account = found!.SingleOrDefault(account =>
            account.Attributes?.GetValueOrDefault(PersonId) is [var id] && id == personId.ToString()
        );
        if (account is not null)
            return account;

        using var response = await http.GetAsync($"{Admin}/users/{personId}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Account>(ct);
    }

    private static Account NewAccountOf(Person person) =>
        Changed(new Account { UserName = person.Email }, person);

    private static Account Changed(Account account, Person person)
    {
        // Keycloak keeps two names. The token joins them again, so it does not matter where they are split.
        var split = person.DisplayName.LastIndexOf(' ');
        return account with
        {
            Enabled = !person.IsBlocked,
            // The name they sign in with follows the e-mail, unless it is another one, as "pat".
            UserName =
                account.UserName == account.Email?.ToLowerInvariant()
                    ? person.Email
                    : account.UserName,
            Email = person.Email,
            FirstName = split < 0 ? person.DisplayName : person.DisplayName[..split],
            LastName = split < 0 ? "" : person.DisplayName[(split + 1)..],
            Attributes = new Dictionary<string, string[]>(account.Attributes ?? [])
            {
                [PersonId] = [person.Id.ToString()],
                [OrganizationId] = [person.OrganizationId.ToString()],
            },
        };
    }

    /// <summary>Only the roles of this system; Keycloak has some of its own.</summary>
    private async Task SetRolesAsync(
        HttpClient http,
        string accountId,
        IReadOnlyList<string> wanted,
        CancellationToken ct
    )
    {
        var address = $"{Admin}/users/{accountId}/role-mappings/realm";
        var has = await http.GetFromJsonAsync<Role[]>(address, ct);
        var surplus = has!
            .Where(role => Roles.All.Contains(role.Name) && !wanted.Contains(role.Name))
            .ToList();
        var missing = wanted.Except(has!.Select(role => role.Name)).ToList();

        // Taken away first: when the second call fails, the person has too little and not too much.
        if (surplus.Count > 0)
            await WriteAsync(
                http,
                HttpMethod.Delete,
                $"users/{accountId}/role-mappings/realm",
                surplus,
                ct
            );
        if (missing.Count == 0)
            return;
        var available = await http.GetFromJsonAsync<Role[]>($"{address}/available", ct);
        var added = missing
            .Select(name =>
                available!.SingleOrDefault(role => role.Name == name)
                ?? throw new AccountRefusedException($"The realm has no role {name}.")
            )
            .ToList();
        await WriteAsync(
            http,
            HttpMethod.Post,
            $"users/{accountId}/role-mappings/realm",
            added,
            ct
        );
    }

    private async Task WriteAsync<T>(
        HttpClient http,
        HttpMethod method,
        string path,
        T body,
        CancellationToken ct
    )
    {
        using var request = new HttpRequestMessage(method, $"{Admin}/{path}");
        request.Content = JsonContent.Create(body);
        using var response = await http.SendAsync(request, ct);
        // Its answer may repeat the address, so only the status is told.
        if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
            throw new AccountRefusedException(
                $"Keycloak answered {(int)response.StatusCode} to {method} of {path.Split('/')[0]}."
            );
        response.EnsureSuccessStatusCode();
    }

    private sealed record Token([property: JsonPropertyName("access_token")] string AccessToken);

    /// <summary>Read and sent back as it is: Keycloak wants both.</summary>
    // ReSharper disable once ClassNeverInstantiated.Local - created by the JSON serializer
    // ReSharper disable once NotAccessedPositionalProperty.Local - read by the JSON serializer
    private sealed record Role(string Id, string Name);

    /// <summary>Only what is read or changed. Keycloak leaves alone what a change does not mention.</summary>
    private sealed record Account
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; init; }

        [JsonPropertyName("username")]
        public string? UserName { get; init; }

        public bool Enabled { get; init; }

        public string? Email { get; init; }

        public string? FirstName { get; init; }

        public string? LastName { get; init; }

        public Dictionary<string, string[]>? Attributes { get; init; }
    }
}
