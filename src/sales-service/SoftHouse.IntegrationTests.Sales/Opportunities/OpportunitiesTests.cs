using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales.Application.ChangeOpportunityStage;
using SoftHouse.Sales.Domain;
using SoftHouse.SharedKernel.Exceptions;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Opportunities;

/// <summary>Opening, moving and listing opportunities over HTTP: endpoint, handler, database, projection.</summary>
public sealed class OpportunitiesTests(SalesHostFixture fixture) : IClassFixture<SalesHostFixture>
{
    private const string Path = "/api/sales/opportunities";

    [Fact]
    public async Task Opened_opportunity_moves_through_the_funnel_and_the_list_follows()
    {
        var seller = TestUser.With(Roles.Sales);
        using var client = fixture.Host.CreateClientFor(seller);
        // Right after registering: the client's projection need not be there yet.
        var clientId = await RegisterClientAsync(client, "Acme");

        var id = await OpenAsync(client, clientId);
        await MoveAsync(client, id, "Lead", "Qualified");
        await MoveAsync(client, id, "Qualified", "Proposal");

        await Eventually.AssertAsync(async () =>
        {
            var row = Assert.Single(await ListAsync(client));
            Assert.Equal(id, row.GetProperty("id").GetGuid());
            Assert.Equal("Online shop", row.GetProperty("title").GetString());
            Assert.Equal("Proposal", row.GetProperty("stage").GetString());
            Assert.Equal("Acme", row.GetProperty("client").GetProperty("name").GetString());
            Assert.Equal(seller.Id, row.GetProperty("salesperson").GetProperty("id").GetGuid());
            Assert.Equal("WebApplication", row.GetProperty("serviceKind").GetString());
            Assert.Equal(44_400.50m, row.GetProperty("estimatedValue").GetDecimal());
            Assert.Equal("PLN", row.GetProperty("currency").GetString());
            Assert.Equal("2026-04-01", row.GetProperty("plannedStart").GetString());
        });
    }

    [Fact]
    public async Task Of_simultaneous_changes_one_wins_and_the_rest_get_a_conflict()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client, await RegisterClientAsync(client, "Acme"));

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => PostStageAsync(client, id, "Lead", "Qualified"))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            var problem = await ReadAsync(refused);
            Assert.Equal(nameof(ConflictException), problem.GetProperty("type").GetString());
            Assert.Equal(
                ChangeOpportunityStageHandler.MovedMessage(OpportunityStage.Qualified),
                problem.GetProperty("detail").GetString()
            );
        }
    }

    [Fact]
    public async Task Another_salesperson_is_forbidden_and_a_manager_is_not()
    {
        var seller = TestUser.With(Roles.Sales);
        using var owner = fixture.Host.CreateClientFor(seller);
        using var colleague = fixture.Host.CreateClientFor(Colleague(seller, Roles.Sales));
        using var manager = fixture.Host.CreateClientFor(Colleague(seller, Roles.SalesManager));
        var id = await OpenAsync(owner, await RegisterClientAsync(owner, "Acme"));

        var refused = await PostStageAsync(colleague, id, "Lead", "Qualified");

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        await MoveAsync(manager, id, "Lead", "Qualified");
    }

    [Fact]
    public async Task Another_organization_finds_neither_the_client_nor_the_opportunity()
    {
        using var ours = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        using var theirs = fixture.Host.CreateClientFor(TestUser.With(Roles.SalesManager));
        var clientId = await RegisterClientAsync(ours, "Acme");
        var id = await OpenAsync(ours, clientId);

        var opened = await PostOpenAsync(theirs, clientId);
        var moved = await PostStageAsync(theirs, id, "Lead", "Qualified");
        var missing = await PostStageAsync(ours, Guid.NewGuid(), "Lead", "Qualified");

        Assert.Equal(HttpStatusCode.NotFound, opened.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, moved.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await Eventually.AssertAsync(async () => Assert.Single(await ListAsync(ours)));
        Assert.Empty(await ListAsync(theirs));
    }

    [Fact]
    public async Task List_is_newest_first_in_pages_and_filtered()
    {
        var seller = TestUser.With(Roles.Sales);
        var colleague = Colleague(seller, Roles.Sales);
        using var first = fixture.Host.CreateClientFor(seller);
        using var second = fixture.Host.CreateClientFor(colleague);
        var acme = await RegisterClientAsync(first, "Acme");
        var birch = await RegisterClientAsync(first, "Birch");
        var oldest = await OpenAsync(first, acme);
        var middle = await OpenAsync(first, birch);
        var newest = await OpenAsync(second, acme);
        var all = NewestFirst(newest, middle, oldest);
        await MoveAsync(first, middle, "Lead", "Negotiation");

        await Eventually.AssertAsync(async () =>
        {
            Assert.Equal(all, await IdsAsync(first, ""));
            Assert.Equal([middle], await IdsAsync(first, "?stage=Negotiation"));
        });

        Assert.Equal(NewestFirst(newest, oldest), await IdsAsync(first, $"?clientId={acme}"));
        Assert.Equal([newest], await IdsAsync(first, $"?salespersonId={colleague.Id}"));
        Assert.Equal(
            [oldest],
            await IdsAsync(first, $"?stage=Lead&clientId={acme}&salespersonId={seller.Id}")
        );
        Assert.Equal(NewestFirst(newest, oldest), await IdsAsync(first, "?search=aCM"));
        Assert.Equal(all, await IdsAsync(first, "?search=line%20SHOP"));
        Assert.Equal([middle], await IdsAsync(first, "?search=shop&stage=Negotiation"));
        Assert.Empty(await IdsAsync(first, "?search=acme&stage=Negotiation"));
        Assert.Empty(await IdsAsync(first, "?search=%25"));
        using var theirs = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        Assert.Empty(await IdsAsync(theirs, "?search=acme"));
        Assert.Equal(all.Take(2), await IdsAsync(first, "?page=1&size=2"));
        Assert.Equal(all.Skip(2), await IdsAsync(first, "?page=2&size=2"));
    }

    [Fact]
    public async Task Closing_is_not_a_stage_to_move_to()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client, await RegisterClientAsync(client, "Acme"));

        var response = await PostStageAsync(client, id, "Lead", "Won");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Offer_versions_stay_in_the_details_and_the_latest_is_accepted()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client, await RegisterClientAsync(client, "Acme"));

        var first = await PostOfferAsync(client, id, 0);
        var second = await client.PostAsJsonAsync(
            $"{Path}/{id}/offers",
            new
            {
                previousVersion = 1,
                pricingModel = "FixedPrice",
                lines = new[] { new { workType = "Development", hours = 300 } },
                fixedAmount = 60_000,
                currency = "EUR",
            }
        );
        var older = await client.PostAsync($"{Path}/{id}/offers/1/accept", null);
        var latest = await client.PostAsync($"{Path}/{id}/offers/2/accept", null);
        var tooLate = await PostOfferAsync(client, id, 2);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, older.StatusCode);
        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLate.StatusCode);

        // Built from the stream, so there is nothing to wait for.
        var details = await client.GetFromJsonAsync<JsonElement>(
            second.Headers.Location?.ToString()
        );
        Assert.Equal(id, details.GetProperty("id").GetGuid());
        Assert.Equal("Online shop", details.GetProperty("title").GetString());
        Assert.Equal(2, details.GetProperty("acceptedOfferVersion").GetInt32());
        var offers = details.GetProperty("offers").EnumerateArray().ToList();
        Assert.Equal([1, 2], offers.Select(o => o.GetProperty("version").GetInt32()));
        Assert.Equal([44_400m, 60_000m], offers.Select(o => o.GetProperty("total").GetDecimal()));
        var line = offers[0].GetProperty("lines")[0];
        Assert.Equal("Development", line.GetProperty("workType").GetString());
        Assert.Equal(200m, line.GetProperty("hours").GetDecimal());
        Assert.Equal(180m, line.GetProperty("hourlyRate").GetDecimal());
    }

    [Fact]
    public async Task Of_simultaneous_drafts_one_becomes_the_version_and_the_rest_conflict()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client, await RegisterClientAsync(client, "Acme"));

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => PostOfferAsync(client, id, 0))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var details = await client.GetFromJsonAsync<JsonElement>($"{Path}/{id}");
        Assert.Equal(1, details.GetProperty("offers").GetArrayLength());
    }

    [Fact]
    public async Task Follow_up_is_planned_and_completed()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client, await RegisterClientAsync(client, "Acme"));
        var dueAt = DateTimeOffset.UtcNow.AddDays(3);

        var scheduled = await client.PostAsJsonAsync(
            $"{Path}/{id}/follow-ups",
            new
            {
                kind = "PhoneCall",
                dueAt,
                note = "Ask about the budget",
            }
        );
        Assert.Equal(HttpStatusCode.Created, scheduled.StatusCode);
        var followUpId = (await ReadAsync(scheduled)).GetProperty("followUpId").GetGuid();

        var planned = await FollowUpAsync();
        Assert.Equal(followUpId, planned.GetProperty("id").GetGuid());
        Assert.Equal("PhoneCall", planned.GetProperty("kind").GetString());
        Assert.Equal(dueAt, planned.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal("Ask about the budget", planned.GetProperty("note").GetString());
        Assert.Equal(JsonValueKind.Null, planned.GetProperty("completedAt").ValueKind);

        var complete = $"{Path}/{id}/follow-ups/{followUpId}/complete";
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(complete, null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsync(complete, null)).StatusCode
        );
        Assert.Equal(
            JsonValueKind.String,
            (await FollowUpAsync()).GetProperty("completedAt").ValueKind
        );
        return;

        async Task<JsonElement> FollowUpAsync() =>
            Assert.Single(
                // ReSharper disable once AccessToDisposedClosure - called only before the client is disposed
                (await client.GetFromJsonAsync<JsonElement>($"{Path}/{id}"))
                    .GetProperty("followUps")
                    .EnumerateArray()
            );
    }

    [Fact]
    public async Task Details_of_another_organizations_opportunity_are_not_found()
    {
        using var ours = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        using var theirs = fixture.Host.CreateClientFor(TestUser.With(Roles.SalesManager));
        var id = await OpenAsync(ours, await RegisterClientAsync(ours, "Acme"));

        var foreign = await theirs.GetAsync($"{Path}/{id}");
        var missing = await ours.GetAsync($"{Path}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Theory]
    [InlineData("EUR", HttpStatusCode.Created)]
    [InlineData("USD", HttpStatusCode.BadRequest)]
    [InlineData(99, HttpStatusCode.BadRequest)]
    [InlineData(null, HttpStatusCode.BadRequest)]
    public async Task Only_known_currencies_are_taken(object? currency, HttpStatusCode expected)
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var clientId = await RegisterClientAsync(client, "Acme");

        var response = await client.PostAsJsonAsync(
            Path,
            new
            {
                title = "Online shop",
                clientId,
                serviceKind = "Consulting",
                estimatedValue = 100,
                currency,
            }
        );

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Only_sales_roles_open_move_and_offer()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.ProjectManager));

        var opened = await PostOpenAsync(client, Guid.NewGuid());
        var moved = await PostStageAsync(client, Guid.NewGuid(), "Lead", "Qualified");
        var drafted = await PostOfferAsync(client, Guid.NewGuid(), 0);
        var accepted = await client.PostAsync($"{Path}/{Guid.NewGuid()}/offers/1/accept", null);

        var followUps = $"{Path}/{Guid.NewGuid()}/follow-ups";
        var scheduled = await client.PostAsJsonAsync(followUps, new { note = "x" });
        var completed = await client.PostAsync($"{followUps}/{Guid.NewGuid()}/complete", null);

        Assert.Equal(HttpStatusCode.Forbidden, scheduled.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, completed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, drafted.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, opened.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, moved.StatusCode);
    }

    private static TestUser Colleague(TestUser user, string role) =>
        TestUser.With(role) with
        {
            OrganizationId = user.OrganizationId,
        };

    private static async Task<Guid> RegisterClientAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/sales/clients", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("clientId").GetGuid();
    }

    private static Task<HttpResponseMessage> PostOpenAsync(HttpClient client, Guid clientId) =>
        client.PostAsJsonAsync(
            Path,
            new
            {
                title = "Online shop",
                clientId,
                serviceKind = "WebApplication",
                estimatedValue = 44_400.50m,
                currency = "pln",
                plannedStart = "2026-04-01",
            }
        );

    private static async Task<Guid> OpenAsync(HttpClient client, Guid clientId)
    {
        var response = await PostOpenAsync(client, clientId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("opportunityId").GetGuid();
    }

    /// <summary>200 h at 180 and 60 h at 140: 44 400.</summary>
    private static Task<HttpResponseMessage> PostOfferAsync(
        HttpClient client,
        Guid id,
        int previousVersion
    ) =>
        client.PostAsJsonAsync(
            $"{Path}/{id}/offers",
            new
            {
                previousVersion,
                pricingModel = "TimeAndMaterials",
                lines = new[]
                {
                    new
                    {
                        workType = "Development",
                        hours = 200,
                        hourlyRate = 180,
                    },
                    new
                    {
                        workType = "Testing",
                        hours = 60,
                        hourlyRate = 140,
                    },
                },
                currency = "PLN",
            }
        );

    private static Task<HttpResponseMessage> PostStageAsync(
        HttpClient client,
        Guid id,
        string from,
        string to
    ) => client.PostAsJsonAsync($"{Path}/{id}/stage", new { from, to });

    private static async Task MoveAsync(HttpClient client, Guid id, string from, string to)
    {
        var response = await PostStageAsync(client, id, from, to);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(to, (await ReadAsync(response)).GetProperty("to").GetString());
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(
        HttpClient client,
        string query = ""
    ) =>
        [
            .. (await client.GetFromJsonAsync<JsonElement>(Path + query))
                .GetProperty("content")
                .EnumerateArray(),
        ];

    /// <summary>As the list sorts: by id. Two ids of one millisecond are in no particular order.</summary>
    private static Guid[] NewestFirst(params Guid[] ids) =>
        [.. ids.OrderByDescending(id => id.ToString(), StringComparer.Ordinal)];

    private static async Task<IEnumerable<Guid>> IdsAsync(HttpClient client, string query) =>
        (await ListAsync(client, query)).Select(row => row.GetProperty("id").GetGuid());

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
