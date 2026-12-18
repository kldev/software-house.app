using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Operations.Projects;
using SoftHouse.IntegrationTests.Shared.Hosts;

namespace SoftHouse.IntegrationTests.Operations.Timesheets;

/// <summary>What tests of timesheets do before the thing they check: a project with a team, and hours on it.</summary>
public abstract class TimesheetsTestBase(OperationsHostFixture fixture)
    : IClassFixture<OperationsHostFixture>
{
    protected const string Path = "/api/timesheets";

    protected OperationsHost Host => fixture.Host;

    /// <summary>A started project with the developer on its team since the beginning of 2026.</summary>
    protected async Task<Guid> StartProjectAsync()
    {
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        var won = SalesMessages.Won(DemoUsers.Pat);
        await Host.SendAsync(won);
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

    protected static object Entry(Guid project, string day, decimal hours) =>
        new
        {
            projectId = project,
            day,
            workType = "Development",
            hours,
            description = "Basket",
        };

    protected static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid project,
        string day,
        decimal hours
    ) => client.PostAsJsonAsync($"{Path}/entries", Entry(project, day, hours));

    protected static async Task<Guid> LogAsync(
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

    protected static Task<JsonElement> MonthAsync(HttpClient client, int month) =>
        client.GetFromJsonAsync<JsonElement>($"{Path}/2026/{month}");

    protected static async Task<IReadOnlyList<string?>> ErrorsAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return
        [
            .. problem.GetProperty("validationErrors").EnumerateArray().Select(e => e.GetString()),
        ];
    }
}
