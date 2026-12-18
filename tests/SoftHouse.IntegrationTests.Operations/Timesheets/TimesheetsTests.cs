using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Operations.Projects;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;
using SoftHouse.Timesheets.Application;

namespace SoftHouse.IntegrationTests.Operations.Timesheets;

/// <summary>
/// Booking hours over HTTP, on projects Delivery runs in the same host. Each test has a month of its own, because the
/// person is always the same.
/// </summary>
public sealed class TimesheetsTests(OperationsHostFixture fixture)
    : IClassFixture<OperationsHostFixture>
{
    private const string Path = "/api/timesheets";

    [Fact]
    public async Task Hours_are_booked_corrected_and_taken_back()
    {
        using var client = fixture.Host.CreateClientFor(DemoUsers.Dev);
        var project = await StartProjectAsync();
        Assert.Equal(0, (await MonthAsync(client, 1)).GetProperty("totalHours").GetDecimal());

        // Right after joining the team, before any projection of Delivery could catch up.
        var first = await LogAsync(client, project, "2026-01-12", 7.5m);
        var second = await LogAsync(client, project, "2026-01-13", 8);
        var changed = await client.PostAsJsonAsync(
            $"{Path}/2026/1/entries/{first}/change",
            Entry(project, "2026-01-14", 6.25m)
        );
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var removed = await client.PostAsync($"{Path}/2026/1/entries/{second}/remove", null);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);

        var month = await MonthAsync(client, 1);
        Assert.Equal("2026-01-01", month.GetProperty("month").GetString());
        Assert.Equal(6.25m, month.GetProperty("totalHours").GetDecimal());
        var entry = Assert.Single(month.GetProperty("entries").EnumerateArray());
        Assert.Equal(first, entry.GetProperty("id").GetGuid());
        Assert.Equal("2026-01-14", entry.GetProperty("day").GetString());
        Assert.Equal("Development", entry.GetProperty("workType").GetString());
        Assert.Equal("Online shop", entry.GetProperty("project").GetProperty("name").GetString());
        Assert.Equal("Acme", entry.GetProperty("project").GetProperty("clientName").GetString());
    }

    [Fact]
    public async Task Not_after_leaving_the_team()
    {
        using var manager = fixture.Host.CreateClientFor(DemoUsers.Pat);
        using var client = fixture.Host.CreateClientFor(DemoUsers.Dev);
        var project = await StartProjectAsync();
        var left = await manager.PostAsJsonAsync(
            $"/api/delivery/projects/{project}/team/{DemoUsers.Dev.Id}/remove",
            new { from = "2026-02-10" }
        );
        Assert.Equal(HttpStatusCode.OK, left.StatusCode);

        await LogAsync(client, project, "2026-02-09", 8);
        var refused = await PostAsync(client, project, "2026-02-10", 8);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal([TimeEntryRules.NotOnTeamMessage], await ErrorsAsync(refused));
    }

    [Fact]
    public async Task A_project_of_another_organization_is_not_there()
    {
        using var stranger = fixture.Host.CreateClientFor(TestUser.With(Roles.Developer));
        var project = await StartProjectAsync();

        var response = await PostAsync(stranger, project, "2026-03-02", 8);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Everybody_sees_only_their_own_month()
    {
        using var client = fixture.Host.CreateClientFor(DemoUsers.Dev);
        using var other = fixture.Host.CreateClientFor(DemoUsers.Dev with { Id = Guid.NewGuid() });
        using var seller = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var project = await StartProjectAsync();
        var entry = await LogAsync(client, project, "2026-04-01", 8);

        Assert.Empty((await MonthAsync(other, 4)).GetProperty("entries").EnumerateArray());
        var removed = await other.PostAsync($"{Path}/2026/4/entries/{entry}/remove", null);
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
        var bySeller = await seller.GetAsync($"{Path}/2026/4");
        Assert.Equal(HttpStatusCode.Forbidden, bySeller.StatusCode);
    }

    [Fact]
    public async Task Of_simultaneous_first_entries_none_is_lost_silently()
    {
        using var client = fixture.Host.CreateClientFor(DemoUsers.Dev);
        var project = await StartProjectAsync();

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => PostAsync(client, project, "2026-05-04", 4))
        );

        Assert.All(responses, r =>
            Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict)
        );
        var saved = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        Assert.NotEqual(0, saved);
        Assert.Equal(
            saved * 4,
            (await MonthAsync(client, 5)).GetProperty("totalHours").GetDecimal()
        );
    }

    [Fact]
    public async Task Simultaneous_entries_never_make_a_day_longer_than_24_hours()
    {
        using var client = fixture.Host.CreateClientFor(DemoUsers.Dev);
        var project = await StartProjectAsync();

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => PostAsync(client, project, "2026-06-01", 10))
        );

        var saved = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        Assert.InRange(saved, 1, 2);
        Assert.Equal(
            saved * 10,
            (await MonthAsync(client, 6)).GetProperty("totalHours").GetDecimal()
        );
    }

    /// <summary>A started project with the developer on its team since the beginning of 2026.</summary>
    private async Task<Guid> StartProjectAsync()
    {
        using var manager = fixture.Host.CreateClientFor(DemoUsers.Pat);
        var won = SalesMessages.Won(DemoUsers.Pat);
        await fixture.Host.SendAsync(won);
        await manager.PlannedProjectAsync(won.OpportunityId);

        var project = $"/api/delivery/projects/{won.OpportunityId}";
        var assigned = await manager.PostAsJsonAsync(
            $"{project}/manager",
            new { managerId = DemoUsers.Pat.Id }
        );
        assigned.EnsureSuccessStatusCode();
        (await manager.PostAsync($"{project}/start", null)).EnsureSuccessStatusCode();
        var added = await manager.PostAsJsonAsync(
            $"{project}/team",
            new
            {
                userId = DemoUsers.Dev.Id,
                workTypes = new[] { "Development" },
                from = "2026-01-01",
            }
        );
        added.EnsureSuccessStatusCode();
        return won.OpportunityId;
    }

    private static object Entry(Guid project, string day, decimal hours) =>
        new
        {
            projectId = project,
            day,
            workType = "Development",
            hours,
            description = "Basket",
        };

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid project,
        string day,
        decimal hours
    ) => client.PostAsJsonAsync($"{Path}/entries", Entry(project, day, hours));

    private static async Task<Guid> LogAsync(
        HttpClient client,
        Guid project,
        string day,
        decimal hours
    )
    {
        var response = await PostAsync(client, project, day, hours);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var logged = await response.Content.ReadFromJsonAsync<JsonElement>();
        return logged.GetProperty("entry").GetProperty("id").GetGuid();
    }

    private static Task<JsonElement> MonthAsync(HttpClient client, int month) =>
        client.GetFromJsonAsync<JsonElement>($"{Path}/2026/{month}");

    private static async Task<IReadOnlyList<string?>> ErrorsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return
        [
            .. problem.GetProperty("validationErrors").EnumerateArray().Select(e => e.GetString()),
        ];
    }
}
