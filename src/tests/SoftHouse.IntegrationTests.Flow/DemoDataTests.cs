using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales.Seed;
using SoftHouse.Seed;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.IntegrationTests.Flow;

/// <summary>One call to Sales.Api fills both hosts, each through its own commands.</summary>
public sealed class DemoDataTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private const string Path = "/api/sales/demo-data";

    private static readonly Dictionary<string, string?> SeedEnabled = new()
    {
        [SeedSetup.EnabledKey] = "true",
    };

    private static readonly TestUser Mia = new(
        DemoPeople.Mia,
        "Mia Manager",
        OrganizationId.From(Guid.Parse("5d2e7c10-3b4f-4a86-9c1d-7e0f2a6b8c01")),
        [Roles.Sales, Roles.SalesManager]
    );

    [Fact]
    public async Task Sales_plays_its_part_and_hands_the_story_to_operations()
    {
        await using var sales = new SalesHost(
            await infrastructure.CreateDatabaseAsync("seed_sales"),
            infrastructure,
            "Testing",
            SeedEnabled
        );
        using var seller = sales.CreateClientFor(Mia);

        var seeded = await seller.PostAsync(Path, null);

        Assert.Equal(HttpStatusCode.OK, seeded.StatusCode);
        Assert.Equal(new SalesSeeded(5, 9), await seeded.Content.ReadFromJsonAsync<SalesSeeded>());
        var again = await seller.PostAsync(Path, null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var problem = await again.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(SalesSeeder.AlreadySeededMessage, Text(problem, "detail"));
        await AssertStagesAsync(seller);

        // Both messages of every sale already wait, and nothing says which one is handled first.
        await using var operations = new OperationsHost(
            await infrastructure.CreateDatabaseAsync("seed_operations"),
            infrastructure,
            "Testing",
            SeedEnabled
        );
        using var manager = operations.CreateClientFor(Mia);
        await AssertProjectsAsync(manager);
        await AssertDatesFollowTheStoryAsync(seller, manager);
        await AssertHoursAsync(operations);
        await AssertFollowUpFromBudgetAsync(seller);
    }

    [Fact]
    public async Task Without_the_setting_there_is_nothing_to_call()
    {
        await using var sales = new SalesHost(
            await infrastructure.CreateDatabaseAsync("no_seed_sales"),
            infrastructure,
            "Testing"
        );
        using var seller = sales.CreateClientFor(Mia);

        var response = await seller.PostAsync(Path, null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static Task AssertStagesAsync(HttpClient seller) =>
        Eventually.AssertAsync(async () =>
            Assert.Equal(
                [
                    ("Loyalty app", "Lead"),
                    ("Security review", "Qualified"),
                    ("Warehouse dashboard", "Proposal"),
                    ("Support contract", "Won"),
                    ("Course platform", "Negotiation"),
                    ("Website refresh", "Lost"),
                    ("Driver app", "Won"),
                    ("Online shop", "Won"),
                    ("Appointment booking", "Won"),
                ],
                (await ListAsync(seller, "/api/sales/opportunities")).Select(row =>
                    (Text(row, "title"), Text(row, "stage"))
                )
            )
        );

    private static Task AssertProjectsAsync(HttpClient manager) =>
        Eventually.AssertAsync(
            async () =>
                Assert.Equal(
                    [
                        ("Support contract", "Planned"),
                        ("Driver app", "OnHold"),
                        ("Online shop", "Active"),
                        ("Appointment booking", "Closed"),
                    ],
                    (await ListAsync(manager, "/api/delivery/projects")).Select(row =>
                        (Text(row, "name"), Text(row, "status"))
                    )
                ),
            TimeSpan.FromSeconds(40)
        );

    private static async Task AssertDatesFollowTheStoryAsync(HttpClient seller, HttpClient manager)
    {
        var booking = (await ListAsync(manager, "/api/delivery/projects")).Last();
        var id = booking.GetProperty("id").GetGuid();
        var sale = await seller.GetFromJsonAsync<JsonElement>($"/api/sales/opportunities/{id}");
        var project = await manager.GetFromJsonAsync<JsonElement>($"/api/delivery/projects/{id}");

        var won = sale.GetProperty("closedAt").GetDateTimeOffset();
        Assert.InRange(DateTimeOffset.UtcNow - won, TimeSpan.FromDays(169), TimeSpan.FromDays(171));
        Assert.Equal(won, project.GetProperty("plannedAt").GetDateTimeOffset());
        Assert.Equal(won.AddDays(3), project.GetProperty("startedAt").GetDateTimeOffset());
        Assert.Equal(
            [("Dev Builder", "Development"), ("Pat Planner", "ProjectManagement")],
            project
                .GetProperty("team")
                .EnumerateArray()
                .Select(member =>
                    (
                        Text(member.GetProperty("person"), "displayName"),
                        member.GetProperty("workTypes").EnumerateArray().Single().GetString()
                    )
                )
        );
        Assert.Equal(
            [("First version", won.AddDays(47)), ("Handover", won.AddDays(117))],
            project
                .GetProperty("milestones")
                .EnumerateArray()
                .Select(milestone =>
                    (
                        Text(milestone, "name"),
                        milestone.GetProperty("reachedAt").GetDateTimeOffset()
                    )
                )
        );
        Assert.Equal(won.AddDays(120), project.GetProperty("closedAt").GetDateTimeOffset());
    }

    /// <summary>
    /// How many hours there are depends on the weekday of the run, so each project is compared with the approved months.
    /// </summary>
    private static async Task AssertHoursAsync(OperationsHost operations)
    {
        using var pat = operations.CreateClientFor(
            Mia with
            {
                Id = DemoPeople.Pat,
                Name = "Pat Planner",
                Roles = [Roles.ProjectManager],
            }
        );
        var thisMonth = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var approved = new Dictionary<Guid, decimal>();
        foreach (var person in new[] { DemoPeople.Pat, DemoPeople.Dev, DemoPeople.Tess })
        {
            using var client = operations.CreateClientFor(
                Mia with
                {
                    Id = person,
                    Roles = [Roles.Developer],
                }
            );
            for (var back = 0; back <= 7; back++)
            {
                var month = thisMonth.AddMonths(-back);
                var sheet = await client.GetFromJsonAsync<JsonElement>(
                    $"/api/timesheets/{month.Year}/{month.Month}"
                );
                if (sheet.GetProperty("entries").GetArrayLength() == 0)
                    continue;

                var waits = person == DemoPeople.Dev && back == 1;
                Assert.Equal(
                    back == 0 ? "Open"
                        : waits ? "Submitted"
                        : "Approved",
                    Text(sheet, "status")
                );
                if (back == 0 || waits)
                    continue;
                foreach (var entry in sheet.GetProperty("entries").EnumerateArray())
                {
                    var project = entry.GetProperty("project").GetProperty("id").GetGuid();
                    approved[project] =
                        approved.GetValueOrDefault(project)
                        + entry.GetProperty("hours").GetDecimal();
                }
            }
        }

        await Eventually.AssertAsync(async () =>
        {
            foreach (var project in await ListAsync(pat, "/api/delivery/projects"))
            {
                var expected = approved.GetValueOrDefault(project.GetProperty("id").GetGuid());
                Assert.Equal(expected, project.GetProperty("usedHours").GetDecimal());
                Assert.InRange(project.GetProperty("usedPercent").GetDecimal(), 0, 100);
            }
        });
        Assert.True(
            approved.Count >= 2,
            "The finished and the running project have approved hours."
        );
        var waiting = Assert.Single(await ListAsync(pat, "/api/timesheets/to-approve"));
        Assert.Equal(DemoPeople.Dev, waiting.GetProperty("person").GetProperty("id").GetGuid());
    }

    /// <summary>The finished project used more than 80% of its hours, and Sales heard about it.</summary>
    private static Task AssertFollowUpFromBudgetAsync(HttpClient seller) =>
        Eventually.AssertAsync(async () =>
        {
            var booking = (await ListAsync(seller, "/api/sales/opportunities")).Last();
            var sale = await seller.GetFromJsonAsync<JsonElement>(
                $"/api/sales/opportunities/{booking.GetProperty("id").GetGuid()}"
            );
            var followUp = Assert.Single(sale.GetProperty("followUps").EnumerateArray());
            Assert.StartsWith("Appointment booking: ", Text(followUp, "note"));
            Assert.Equal(JsonValueKind.Null, followUp.GetProperty("scheduledBy").ValueKind);
        });

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(HttpClient client, string path)
    {
        var list = await client.GetFromJsonAsync<JsonElement>(path);
        return [.. list.GetProperty("content").EnumerateArray()];
    }

    private static string? Text(JsonElement row, string name) => row.GetProperty(name).GetString();
}
