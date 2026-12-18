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
        Assert.Equal(won.AddDays(120), project.GetProperty("closedAt").GetDateTimeOffset());
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(HttpClient client, string path)
    {
        var list = await client.GetFromJsonAsync<JsonElement>(path);
        return [.. list.GetProperty("content").EnumerateArray()];
    }

    private static string? Text(JsonElement row, string name) => row.GetProperty(name).GetString();
}
