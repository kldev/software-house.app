using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.People.Application;
using SoftHouse.People.Application.BlockPerson;
using SoftHouse.People.Application.ChangePerson;
using SoftHouse.People.Application.Port;
using SoftHouse.People.Application.RegisterOrganization;
using SoftHouse.People.Application.SetTemporaryPassword;
using SoftHouse.People.Application.UnblockPerson;
using SoftHouse.People.Documents;
using SoftHouse.SharedKernel.Security;
using Wolverine;

namespace SoftHouse.IntegrationTests.Operations.People;

/// <summary>
/// An administrator's requests, and what the identity provider is told after them. The provider is a fake here; the real
/// Keycloak is in SoftHouse.IntegrationTests.Login.
/// </summary>
public sealed class PeopleAccountsTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private const string People = "/api/delivery/people";

    [Fact]
    public async Task A_new_person_gets_an_account_and_then_a_password()
    {
        var accounts = new FakeAccounts { IsDown = true };
        await using var host = await HostAsync("accounts_new", accounts);
        var admin = await AdministratorAsync(host);
        using var client = host.CreateClientFor(admin);

        var id = await AddAsync(client, "Bob Example", "bob@example.com");

        // Added although the provider does not answer, and the account comes when it does again.
        Assert.Equal("Pending", await AccountAsync(client, id));
        await Eventually.AssertAsync(() =>
        {
            Assert.True(accounts.Refusals > 0);
            return Task.CompletedTask;
        });
        var down = await client.PostAsync($"{People}/{id}/temporary-password", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
        Assert.Contains(
            SetTemporaryPasswordHandler.UnavailableMessage,
            await down.Content.ReadAsStringAsync()
        );

        accounts.IsDown = false;
        await Eventually.AssertAsync(
            async () => Assert.Equal("Ready", await AccountAsync(client, id)),
            TimeSpan.FromSeconds(30)
        );
        Assert.Equal(admin.OrganizationId.Value, accounts.Known[id].OrganizationId);

        var answer = await client.PostAsync($"{People}/{id}/temporary-password", null);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.True(answer.Headers.CacheControl!.NoStore);
        var password = (await answer.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("password")
            .GetString()!;
        Assert.Equal(16, password.Length);
        Assert.Equal(password, accounts.Passwords[id]);
    }

    [Fact]
    public async Task A_change_reaches_the_account_and_a_refused_one_can_be_corrected()
    {
        var accounts = new FakeAccounts { RefusedEmail = "taken@example.com" };
        await using var host = await HostAsync("accounts_change", accounts);
        using var client = host.CreateClientFor(await AdministratorAsync(host));

        var id = await AddAsync(client, "Bob Example", "taken@example.com");
        await Eventually.AssertAsync(async () =>
            Assert.Equal("Refused", await AccountAsync(client, id))
        );
        var early = await client.PostAsync($"{People}/{id}/temporary-password", null);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Contains(
            SetTemporaryPasswordHandler.NoAccountMessage,
            await early.Content.ReadAsStringAsync()
        );

        var changed = await ChangeAsync(
            client,
            id,
            "Bob Renamed",
            "bob@example.com",
            Roles.ProjectManager
        );
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        await Eventually.AssertAsync(async () =>
            Assert.Equal("Ready", await AccountAsync(client, id))
        );
        var known = accounts.Known[id];
        Assert.Equal(("Bob Renamed", "bob@example.com"), (known.DisplayName, known.Email));
        Assert.Equal([Roles.ProjectManager], known.Roles);
    }

    [Fact]
    public async Task An_address_belongs_to_one_person_in_the_whole_system()
    {
        await using var host = await HostAsync("accounts_email", new FakeAccounts());
        using var first = host.CreateClientFor(await AdministratorAsync(host));
        using var second = host.CreateClientFor(await AdministratorAsync(host));
        await AddAsync(first, "Bob Example", "bob@example.com");

        var answers = await Task.WhenAll(
            PostAsync(second, "Bob Again", "BOB@example.com"),
            PostAsync(first, "Cid Example", "cid@example.com"),
            PostAsync(second, "Cid Again", "Cid@example.com")
        );

        Assert.Equal(HttpStatusCode.Conflict, answers[0].StatusCode);
        Assert.Contains(
            PeopleAccess.EmailTakenMessage,
            await answers[0].Content.ReadAsStringAsync()
        );
        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.Conflict],
            answers[1..].Select(answer => answer.StatusCode).Order()
        );
    }

    [Fact]
    public async Task Only_an_administrator_and_only_in_their_own_organization()
    {
        var accounts = new FakeAccounts();
        await using var host = await HostAsync("accounts_walls", accounts);
        using var owner = host.CreateClientFor(await AdministratorAsync(host));
        using var stranger = host.CreateClientFor(await AdministratorAsync(host));
        using var manager = host.CreateClientFor(TestUser.With(Roles.ProjectManager));
        var id = await AddAsync(owner, "Bob Example", "bob@example.com");

        foreach (
            var (client, expected) in new[]
            {
                (stranger, HttpStatusCode.NotFound),
                (manager, HttpStatusCode.Forbidden),
            }
        )
        {
            var change = await ChangeAsync(client, id, "X", "x@example.com", Roles.Developer);
            Assert.Equal(expected, change.StatusCode);
            Assert.Equal(expected, (await client.GetAsync($"{People}/{id}")).StatusCode);
            var password = await client.PostAsync($"{People}/{id}/temporary-password", null);
            Assert.Equal(expected, password.StatusCode);
            foreach (var action in new[] { "block", "unblock" })
                Assert.Equal(
                    expected,
                    (await client.PostAsync($"{People}/{id}/{action}", null)).StatusCode
                );
        }
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await PostAsync(manager, "X", "x@example.com")).StatusCode
        );
        Assert.Empty(accounts.Passwords);
        Assert.False(await IsBlockedAsync(owner, id));
    }

    [Fact]
    public async Task The_list_has_everybody_of_the_organization_by_name()
    {
        await using var host = await HostAsync("accounts_list", new FakeAccounts());
        using var owner = host.CreateClientFor(await AdministratorAsync(host));
        using var stranger = host.CreateClientFor(await AdministratorAsync(host));
        using var manager = host.CreateClientFor(TestUser.With(Roles.ProjectManager));
        await AddAsync(owner, "cid Example", "cid@example.com");
        await AddAsync(owner, "Bob Example", "bob@example.com", Roles.ProjectManager);
        await AddAsync(stranger, "Ann Example", "ann@example.com");

        var people = await owner.GetFromJsonAsync<JsonElement[]>($"{People}/details");

        Assert.Equal(
            ["bob@example.com", "cid@example.com"],
            people!.Select(person => person.GetProperty("email").GetString())
        );
        Assert.Equal(Roles.ProjectManager, people![0].GetProperty("roles")[0].GetString());
        Assert.True(people[0].TryGetProperty("account", out _));
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await manager.GetAsync($"{People}/details")).StatusCode
        );
    }

    [Fact]
    public async Task An_administrator_keeps_their_own_role()
    {
        await using var host = await HostAsync("accounts_own_role", new FakeAccounts());
        var admin = await AdministratorAsync(host);
        using var client = host.CreateClientFor(admin);
        var id = await AddAsync(client, "Bea Example", "bea@example.com", Roles.OrganizationAdmin);
        using var added = host.CreateClientFor(admin with { Id = id });

        var own = await ChangeAsync(added, id, "Bea", "bea@example.com", Roles.Developer);
        Assert.Equal(HttpStatusCode.BadRequest, own.StatusCode);
        Assert.Contains(ChangePersonHandler.OwnRoleMessage, await own.Content.ReadAsStringAsync());

        var byAnother = await ChangeAsync(client, id, "Bea", "bea@example.com", Roles.Developer);
        Assert.Equal(HttpStatusCode.NoContent, byAnother.StatusCode);
    }

    [Fact]
    public async Task A_blocked_person_cannot_be_chosen_and_comes_back_as_they_were()
    {
        var accounts = new FakeAccounts();
        await using var host = await HostAsync("accounts_block", accounts);
        var admin = await AdministratorAsync(host);
        using var client = host.CreateClientFor(admin);
        var id = await AddAsync(client, "Bob Example", "bob@example.com");

        var blocked = await client.PostAsync($"{People}/{id}/block", null);

        Assert.Equal(HttpStatusCode.NoContent, blocked.StatusCode);
        await Eventually.AssertAsync(async () =>
        {
            Assert.True(accounts.Known[id].IsBlocked);
            Assert.Equal("Ready", await AccountAsync(client, id));
        });
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>(People))!);
        Assert.Single((await client.GetFromJsonAsync<JsonElement[]>($"{People}/details"))!);
        var password = await client.PostAsync($"{People}/{id}/temporary-password", null);
        Assert.Equal(HttpStatusCode.BadRequest, password.StatusCode);
        Assert.Contains(
            SetTemporaryPasswordHandler.BlockedMessage,
            await password.Content.ReadAsStringAsync()
        );
        // A correction does not let them in again.
        await ChangeAsync(client, id, "Bob Renamed", "bob@example.com", Roles.Developer);
        Assert.True(await IsBlockedAsync(client, id));

        var unblocked = await client.PostAsync($"{People}/{id}/unblock", null);

        Assert.Equal(HttpStatusCode.NoContent, unblocked.StatusCode);
        await Eventually.AssertAsync(() =>
        {
            Assert.False(accounts.Known[id].IsBlocked);
            return Task.CompletedTask;
        });
        var listed = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>(People))!);
        Assert.Equal("Bob Renamed", listed.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Nobody_blocks_or_unblocks_themselves()
    {
        await using var host = await HostAsync("accounts_block_self", new FakeAccounts());
        var admin = await AdministratorAsync(host);
        using var client = host.CreateClientFor(admin);
        var id = await AddAsync(client, "Bea Example", "bea@example.com", Roles.OrganizationAdmin);
        using var added = host.CreateClientFor(admin with { Id = id });

        var own = await added.PostAsync($"{People}/{id}/block", null);
        Assert.Equal(HttpStatusCode.BadRequest, own.StatusCode);
        Assert.Contains(BlockPersonHandler.SelfMessage, await own.Content.ReadAsStringAsync());

        // Blocked by another one, with a token that is still good for some minutes.
        await client.PostAsync($"{People}/{id}/block", null);
        own = await added.PostAsync($"{People}/{id}/unblock", null);
        Assert.Equal(HttpStatusCode.BadRequest, own.StatusCode);
        Assert.Contains(UnblockPersonHandler.SelfMessage, await own.Content.ReadAsStringAsync());
        Assert.True(await IsBlockedAsync(client, id));
    }

    [Fact]
    public async Task Without_a_secret_people_are_added_and_accounts_left_alone()
    {
        await using var host = await HostAsync("accounts_external", null);
        using var client = host.CreateClientFor(await AdministratorAsync(host));

        var id = await AddAsync(client, "Bob Example", "bob@example.com");

        Assert.Equal("External", await AccountAsync(client, id));
        var password = await client.PostAsync($"{People}/{id}/temporary-password", null);
        Assert.Equal(HttpStatusCode.Conflict, password.StatusCode);
        Assert.Contains(PeopleAccess.NotManagedMessage, await password.Content.ReadAsStringAsync());
        // Not "done" while they can still sign in.
        var block = await client.PostAsync($"{People}/{id}/block", null);
        Assert.Equal(HttpStatusCode.Conflict, block.StatusCode);
        Assert.False(await IsBlockedAsync(client, id));
    }

    private async Task<OperationsHost> HostAsync(string database, FakeAccounts? accounts)
    {
        var host = new OperationsHost(
            await infrastructure.CreateDatabaseAsync(database),
            infrastructure,
            "Testing",
            configureServices: services =>
            {
                if (accounts is not null)
                    services.AddSingleton<IAccounts>(accounts);
            }
        );
        _ = host.CreateClient();
        return host;
    }

    private static async Task<TestUser> AdministratorAsync(OperationsHost host)
    {
        var admin = TestUser.With(Roles.OrganizationAdmin);
        await using var scope = host.Services.CreateAsyncScope();
        await scope
            .ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync(new RegisterOrganization(admin.OrganizationId.Value, "A House"));
        return admin;
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string displayName,
        string email,
        string role = Roles.Developer
    ) =>
        client.PostAsJsonAsync(
            People,
            new
            {
                displayName,
                email,
                roles = new[] { role },
            }
        );

    private static async Task<Guid> AddAsync(
        HttpClient client,
        string displayName,
        string email,
        string role = Roles.Developer
    )
    {
        var answer = await PostAsync(client, displayName, email, role);
        Assert.Equal(HttpStatusCode.Created, answer.StatusCode);
        return (await answer.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("personId")
            .GetGuid();
    }

    private static Task<HttpResponseMessage> ChangeAsync(
        HttpClient client,
        Guid id,
        string displayName,
        string email,
        string role
    ) =>
        client.PutAsJsonAsync(
            $"{People}/{id}",
            new
            {
                displayName,
                email,
                roles = new[] { role },
            }
        );

    private static async Task<string?> AccountAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<JsonElement>($"{People}/{id}"))
            .GetProperty("account")
            .GetString();

    private static async Task<bool> IsBlockedAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<JsonElement>($"{People}/{id}"))
            .GetProperty("isBlocked")
            .GetBoolean();

    private sealed class FakeAccounts : IAccounts
    {
        private int _refusals;

        public volatile bool IsDown;

        public string? RefusedEmail { get; init; }

        public int Refusals => _refusals;

        public ConcurrentDictionary<Guid, Person> Known { get; } = [];

        public ConcurrentDictionary<Guid, string> Passwords { get; } = [];

        public bool AreManaged => true;

        public Task SynchronizeAsync(Person person, CancellationToken ct)
        {
            ThrowWhenDown();
            if (person.Email == RefusedEmail)
                throw new AccountRefusedException("Taken.");
            Known[person.Id] = person;
            return Task.CompletedTask;
        }

        public Task<bool> SetTemporaryPasswordAsync(
            Guid personId,
            string password,
            CancellationToken ct
        )
        {
            ThrowWhenDown();
            if (!Known.ContainsKey(personId))
                return Task.FromResult(false);
            Passwords[personId] = password;
            return Task.FromResult(true);
        }

        private void ThrowWhenDown()
        {
            if (!IsDown)
                return;
            Interlocked.Increment(ref _refusals);
            throw new HttpRequestException("Down.");
        }
    }
}
