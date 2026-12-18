using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Clients;

/// <summary>
/// The contact people of a client, and whom an opportunity points at. Documents and streams, so nothing here waits.
/// </summary>
public sealed class ContactsTests(SalesHostFixture fixture) : IClassFixture<SalesHostFixture>
{
    private const string Clients = "/api/sales/clients";
    private const string Opportunities = "/api/sales/opportunities";

    [Fact]
    public async Task People_are_added_corrected_and_removed()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var clientId = await RegisterAsync(client, "Acme");
        var zoe = await AddAsync(client, clientId, "Zoe Example");
        var al = await AddAsync(client, clientId, "Al Example");

        var changed = await client.PutAsJsonAsync(
            $"{Clients}/{clientId}/contacts/{zoe}",
            new { name = "Bea Example", phone = "+1 202 555 0101" }
        );

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var details = await client.GetFromJsonAsync<JsonElement>($"{Clients}/{clientId}");
        Assert.Equal("Acme", details.GetProperty("name").GetString());
        var people = details.GetProperty("contacts").EnumerateArray().ToList();
        Assert.Equal([al, zoe], people.Select(p => p.GetProperty("id").GetGuid()));
        Assert.Equal("Bea Example", people[1].GetProperty("name").GetString());
        Assert.Equal("+1 202 555 0101", people[1].GetProperty("phone").GetString());
        // The whole person is replaced, so the address is gone with the old name.
        Assert.Equal(JsonValueKind.Null, people[1].GetProperty("email").ValueKind);

        var removed = await client.DeleteAsync($"{Clients}/{clientId}/contacts/{al}");
        var again = await client.DeleteAsync($"{Clients}/{clientId}/contacts/{al}");
        var tooLate = await client.PutAsJsonAsync(
            $"{Clients}/{clientId}/contacts/{al}",
            new { name = "Al", email = "al@example.com" }
        );

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, tooLate.StatusCode);
        Assert.Equal([zoe], await ContactIdsAsync(client, clientId));
    }

    [Fact]
    public async Task An_opportunity_is_opened_with_a_contact_who_can_be_replaced()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var clientId = await RegisterAsync(client, "Acme");
        var jo = await AddAsync(client, clientId, "Jo Example");
        var al = await AddAsync(client, clientId, "Al Example");
        var stranger = await AddAsync(client, await RegisterAsync(client, "Birch"), "Sam Example");

        var opened = await OpenAsync(client, clientId, jo);
        Assert.Equal(HttpStatusCode.Created, opened.StatusCode);
        var path = opened.Headers.Location!.ToString();
        Assert.Equal(jo, await ContactOfAsync(client, path));

        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync(client, path, al)).StatusCode);
        Assert.Equal(al, await ContactOfAsync(client, path));

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ChooseAsync(client, path, stranger)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await OpenAsync(client, clientId, stranger)).StatusCode
        );
        Assert.Equal(al, await ContactOfAsync(client, path));

        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync(client, path, null)).StatusCode);
        Assert.Null(await ContactOfAsync(client, path));
    }

    [Fact]
    public async Task Another_organization_finds_neither_the_client_nor_its_people()
    {
        using var ours = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        using var theirs = fixture.Host.CreateClientFor(TestUser.With(Roles.SalesManager));
        var clientId = await RegisterAsync(ours, "Acme");
        var jo = await AddAsync(ours, clientId, "Jo Example");
        var person = $"{Clients}/{clientId}/contacts/{jo}";
        var values = new { name = "Jo", email = "jo@example.com" };

        HttpStatusCode[] answers =
        [
            (await theirs.GetAsync($"{Clients}/{clientId}")).StatusCode,
            (await theirs.PostAsJsonAsync($"{Clients}/{clientId}/contacts", values)).StatusCode,
            (await theirs.PutAsJsonAsync(person, values)).StatusCode,
            (await theirs.DeleteAsync(person)).StatusCode,
        ];

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer));
        Assert.Equal([jo], await ContactIdsAsync(ours, clientId));
    }

    [Theory]
    [InlineData(Roles.ProjectManager)]
    [InlineData(Roles.Developer)]
    public async Task Only_sales_roles_see_and_change_them(string role)
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(role));
        var path = $"{Clients}/{Guid.NewGuid()}";
        var person = $"{path}/contacts/{Guid.NewGuid()}";

        HttpStatusCode[] answers =
        [
            (await client.GetAsync(path)).StatusCode,
            (await client.PostAsJsonAsync($"{path}/contacts", new { name = "Jo" })).StatusCode,
            (await client.PutAsJsonAsync(person, new { name = "Jo" })).StatusCode,
            (await client.DeleteAsync(person)).StatusCode,
            (await ChooseAsync(client, $"{Opportunities}/{Guid.NewGuid()}", null)).StatusCode,
        ];

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Forbidden, answer));
    }

    private static async Task<Guid> RegisterAsync(HttpClient client, string name) =>
        (await CreatedAsync(await client.PostAsJsonAsync(Clients, new { name })))
            .GetProperty("clientId")
            .GetGuid();

    private static async Task<Guid> AddAsync(HttpClient client, Guid clientId, string name) =>
        (
            await CreatedAsync(
                await client.PostAsJsonAsync(
                    $"{Clients}/{clientId}/contacts",
                    new { name, email = "someone@example.com" }
                )
            )
        )
            .GetProperty("id")
            .GetGuid();

    private static Task<HttpResponseMessage> OpenAsync(
        HttpClient client,
        Guid clientId,
        Guid contactId
    ) =>
        client.PostAsJsonAsync(
            Opportunities,
            new
            {
                title = "Online shop",
                clientId,
                serviceKind = "Consulting",
                estimatedValue = 100,
                currency = "EUR",
                contactId,
            }
        );

    private static Task<HttpResponseMessage> ChooseAsync(
        HttpClient client,
        string opportunity,
        Guid? contactId
    ) => client.PostAsJsonAsync($"{opportunity}/contact", new { contactId });

    private static async Task<Guid?> ContactOfAsync(HttpClient client, string opportunity)
    {
        var contact = (await client.GetFromJsonAsync<JsonElement>(opportunity)).GetProperty(
            "contactId"
        );
        return contact.ValueKind == JsonValueKind.Null ? null : contact.GetGuid();
    }

    private static async Task<IEnumerable<Guid>> ContactIdsAsync(
        HttpClient client,
        Guid clientId
    ) =>
        (await client.GetFromJsonAsync<JsonElement>($"{Clients}/{clientId}"))
            .GetProperty("contacts")
            .EnumerateArray()
            .Select(c => c.GetProperty("id").GetGuid());

    private static async Task<JsonElement> CreatedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
