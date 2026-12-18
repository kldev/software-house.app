using System.Net;
using System.Text.Json;
using SoftHouse.Delivery.Application;
using SoftHouse.Delivery.Application.AssignProjectManager;
using SoftHouse.Delivery.Application.StartProject;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Operations.Projects;

/// <summary>Running a project over HTTP, by people of the demo catalogue: only they can be assigned.</summary>
public sealed class ProjectLifecycleTests(OperationsHostFixture fixture)
    : IClassFixture<OperationsHostFixture>
{
    private const string Path = "/api/delivery/projects";

    private static readonly TestUser Pat = DemoUsers.Pat;

    private static readonly Guid Developer = DemoUsers.Dev.Id;
    private static readonly Guid Outsider = Guid.Parse("0f8b5a52-6c1e-4d7a-9b3e-2a1c5d7e9f07");

    [Fact]
    public async Task From_planned_to_closed()
    {
        using var client = fixture.Host.CreateClientFor(Pat);
        var id = await PlanAsync(client);

        await AssertRefusedAsync(
            HttpStatusCode.Forbidden,
            await PostAsync(client, id, "start"),
            DeliveryAccess.NotManagerMessage
        );
        await DoAsync(client, id, "manager", new { managerId = Pat.Id });
        await DoAsync(client, id, "start");
        await AssertListedAsync(client, id, "Active");

        await DoAsync(client, id, "hold", new { reason = "Waiting for the client" });
        var held = await DetailsAsync(client, id);
        Assert.Equal("OnHold", held.GetProperty("status").GetString());
        Assert.Equal("Waiting for the client", held.GetProperty("holdReason").GetString());
        await AssertListedAsync(client, id, "OnHold");

        await DoAsync(client, id, "resume");
        await DoAsync(client, id, "close");
        var closed = await DetailsAsync(client, id);
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
        Assert.Equal(
            "Pat Planner",
            closed.GetProperty("manager").GetProperty("displayName").GetString()
        );
        Assert.Equal(JsonValueKind.String, closed.GetProperty("startedAt").ValueKind);
        Assert.Equal(JsonValueKind.String, closed.GetProperty("closedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, closed.GetProperty("holdReason").ValueKind);
        await AssertListedAsync(client, id, "Closed");

        await AssertRefusedAsync(
            HttpStatusCode.BadRequest,
            await PostAsync(client, id, "resume"),
            DeliveryAccess.ClosedMessage
        );
    }

    [Fact]
    public async Task A_planned_one_is_cancelled_and_stays_so()
    {
        using var client = fixture.Host.CreateClientFor(Pat);
        var id = await PlanAsync(client);
        await DoAsync(client, id, "manager", new { managerId = Pat.Id });

        await DoAsync(client, id, "cancel", new { reason = "The client gave up" });

        var cancelled = await DetailsAsync(client, id);
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        Assert.Equal("The client gave up", cancelled.GetProperty("cancelReason").GetString());
        Assert.Equal(JsonValueKind.String, cancelled.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, cancelled.GetProperty("startedAt").ValueKind);
        await AssertListedAsync(client, id, "Cancelled");
        await AssertRefusedAsync(
            HttpStatusCode.BadRequest,
            await PostAsync(client, id, "start"),
            DeliveryAccess.CancelledMessage
        );
    }

    [Fact]
    public async Task Only_a_project_manager_of_the_organization_can_be_assigned()
    {
        using var client = fixture.Host.CreateClientFor(Pat);
        var id = await PlanAsync(client);

        await AssertRefusedAsync(
            HttpStatusCode.BadRequest,
            await PostAsync(client, id, "manager", new { managerId = Developer }),
            AssignProjectManagerHandler.NotAManagerMessage
        );
        var outsider = await PostAsync(client, id, "manager", new { managerId = Outsider });
        Assert.Equal(HttpStatusCode.NotFound, outsider.StatusCode);
    }

    [Fact]
    public async Task Team_is_put_together_and_changed()
    {
        using var client = fixture.Host.CreateClientFor(Pat);
        var id = await PlanAsync(client);
        await DoAsync(client, id, "manager", new { managerId = Pat.Id });

        var added = await PostAsync(
            client,
            id,
            "team",
            new
            {
                userId = Developer,
                workTypes = new[] { "Development", "Testing" },
                from = "2026-03-02",
            }
        );
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var outsider = await PostAsync(
            client,
            id,
            "team",
            new
            {
                userId = Outsider,
                workTypes = new[] { "Testing" },
                from = "2026-03-02",
            }
        );
        Assert.Equal(HttpStatusCode.NotFound, outsider.StatusCode);
        await DoAsync(client, id, $"team/{Developer}/remove", new { from = "2026-04-01" });

        var member = Assert.Single(
            (await DetailsAsync(client, id)).GetProperty("team").EnumerateArray()
        );
        Assert.Equal(
            "Dev Builder",
            member.GetProperty("person").GetProperty("displayName").GetString()
        );
        Assert.Equal(
            ["Development", "Testing"],
            member.GetProperty("workTypes").EnumerateArray().Select(type => type.GetString())
        );
        Assert.Equal("2026-03-02", member.GetProperty("from").GetString());
        Assert.Equal("2026-03-31", member.GetProperty("to").GetString());
    }

    [Fact]
    public async Task Milestones_are_added_reached_and_removed()
    {
        using var client = fixture.Host.CreateClientFor(Pat);
        using var developer = fixture.Host.CreateClientFor(Pat with { Roles = [Roles.Developer] });
        var id = await PlanAsync(client);
        await DoAsync(client, id, "manager", new { managerId = Pat.Id });
        await DoAsync(client, id, "start");
        var launch = await AddMilestoneAsync(client, id, "Launch", "2026-06-01");
        var first = await AddMilestoneAsync(client, id, "First version", "2026-04-15");
        var mistake = await AddMilestoneAsync(client, id, "Frist version", "2026-04-15");

        await DoAsync(client, id, $"milestones/{first}/reach");
        var path = $"{Path}/{id}/milestones";
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await developer.DeleteAsync($"{path}/{mistake}")).StatusCode
        );
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{path}/{mistake}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.DeleteAsync($"{path}/{mistake}")).StatusCode
        );

        Assert.Equal(
            [
                (first, "First version", "2026-04-15", JsonValueKind.String),
                (launch, "Launch", "2026-06-01", JsonValueKind.Null),
            ],
            (await DetailsAsync(client, id))
                .GetProperty("milestones")
                .EnumerateArray()
                .Select(milestone =>
                    (
                        milestone.GetProperty("id").GetGuid(),
                        milestone.GetProperty("name").GetString(),
                        milestone.GetProperty("dueOn").GetString(),
                        milestone.GetProperty("reachedAt").ValueKind
                    )
                )
        );
    }

    [Theory]
    [InlineData("manager")]
    [InlineData("start")]
    [InlineData("cancel")]
    [InlineData("hold")]
    [InlineData("resume")]
    [InlineData("close")]
    [InlineData("team")]
    [InlineData("milestones")]
    [InlineData("milestones/0f8b5a52-6c1e-4d7a-9b3e-2a1c5d7e9f05/reach")]
    [InlineData("team/0f8b5a52-6c1e-4d7a-9b3e-2a1c5d7e9f05/remove")]
    public async Task Other_roles_are_refused_and_other_organizations_find_nothing(string operation)
    {
        using var manager = fixture.Host.CreateClientFor(Pat);
        var id = await PlanAsync(manager);
        await DoAsync(manager, id, "manager", new { managerId = Pat.Id });
        using var developer = fixture.Host.CreateClientFor(Pat with { Roles = [Roles.Developer] });
        using var stranger = fixture.Host.CreateClientFor(TestUser.With(Roles.ProjectManager));
        var body = new { managerId = Pat.Id, reason = "Because" };

        var byDeveloper = await PostAsync(developer, id, operation, body);
        var byStranger = await PostAsync(stranger, id, operation, body);

        Assert.Equal(HttpStatusCode.Forbidden, byDeveloper.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
    }

    [Fact]
    public async Task Of_simultaneous_starts_one_succeeds()
    {
        using var client = fixture.Host.CreateClientFor(Pat);
        var id = await PlanAsync(client);
        await DoAsync(client, id, "manager", new { managerId = Pat.Id });

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => PostAsync(client, id, "start"))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
            await AssertRefusedAsync(
                HttpStatusCode.BadRequest,
                refused,
                StartProjectHandler.NotPlannedMessage
            );
    }

    [Fact]
    public async Task List_shows_only_the_organization_by_page_the_last_sold_first()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        using var other = fixture.Host.CreateClientFor(Pat);
        var user = TestUser.With(Roles.Developer);
        using var reader = fixture.Host.CreateClientFor(user);
        // The later sale has the older id and comes first: the order must be that of the sales.
        var laterSale = SalesMessages.Won(user);
        var earlierSale = SalesMessages.Won(user) with
        {
            OccurredAt = laterSale.OccurredAt.AddDays(-1),
        };
        await fixture.Host.SendAsync(laterSale);
        await reader.PlannedProjectAsync(laterSale.OpportunityId);
        await fixture.Host.SendAsync(earlierSale);

        await Eventually.AssertAsync(async () =>
        {
            // ReSharper disable AccessToDisposedClosure - awaited before the client is disposed
            var first = await reader.GetFromJsonAsync<JsonElement>($"{Path}?size=1");
            var second = await reader.GetFromJsonAsync<JsonElement>($"{Path}?size=1&page=2");
            // ReSharper restore AccessToDisposedClosure
            Assert.Equal(laterSale.OpportunityId, Assert.Single(Ids(first)));
            Assert.True(first.GetProperty("hasMore").GetBoolean());
            Assert.Equal(earlierSale.OpportunityId, Assert.Single(Ids(second)));
            Assert.False(second.GetProperty("hasMore").GetBoolean());
        });
        Assert.Empty(Ids(await client.GetFromJsonAsync<JsonElement>(Path)));
        Assert.DoesNotContain(
            laterSale.OpportunityId,
            Ids(await other.GetFromJsonAsync<JsonElement>($"{Path}?size=200"))
        );
    }

    private static async Task<Guid> AddMilestoneAsync(
        HttpClient client,
        Guid project,
        string name,
        string dueOn
    )
    {
        var response = await PostAsync(client, project, "milestones", new { name, dueOn });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var added = await response.Content.ReadFromJsonAsync<JsonElement>();
        return added.GetProperty("milestoneId").GetGuid();
    }

    private async Task<Guid> PlanAsync(HttpClient client)
    {
        var won = SalesMessages.Won(Pat);
        await fixture.Host.SendAsync(won);
        await client.PlannedProjectAsync(won.OpportunityId);
        return won.OpportunityId;
    }

    private static Task AssertListedAsync(HttpClient client, Guid id, string status) =>
        Eventually.AssertAsync(async () =>
        {
            var list = await client.GetFromJsonAsync<JsonElement>(
                $"{Path}?status={status}&managerId={Pat.Id}&size=200"
            );
            Assert.Contains(id, Ids(list));
            Assert.All(list.GetProperty("content").EnumerateArray(), row =>
                Assert.Equal(status, row.GetProperty("status").GetString())
            );
        });

    private static IReadOnlyList<Guid> Ids(JsonElement list) =>
        [
            .. list.GetProperty("content")
                .EnumerateArray()
                .Select(row => row.GetProperty("id").GetGuid()),
        ];

    private static Task<JsonElement> DetailsAsync(HttpClient client, Guid id) =>
        client.GetFromJsonAsync<JsonElement>($"{Path}/{id}");

    private static async Task DoAsync(
        HttpClient client,
        Guid id,
        string operation,
        object? body = null
    )
    {
        var response = await PostAsync(client, id, operation, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid id,
        string operation,
        object? body = null
    ) =>
        body is null
            ? client.PostAsync($"{Path}/{id}/{operation}", null)
            : client.PostAsJsonAsync($"{Path}/{id}/{operation}", body);

    private static async Task AssertRefusedAsync(
        HttpStatusCode status,
        HttpResponseMessage response,
        string message
    )
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            (status, message),
            (response.StatusCode, problem.GetProperty("detail").GetString())
        );
    }
}
