using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Seed;
using SoftHouse.SharedKernel.Security;
using SoftHouse.SharedKernel.Tenant;

namespace SoftHouse.IntegrationTests.Flow;

/// <summary>The whole circle: sold, delivered, hours approved, and back to the salesperson.</summary>
public sealed class UsedBudgetPlansAFollowUpTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    private static readonly OrganizationId Organization = OrganizationId.From(
        Guid.Parse("5d2e7c10-3b4f-4a86-9c1d-7e0f2a6b8c01")
    );

    private static readonly TestUser Pat = new(
        DemoPeople.Pat,
        "Pat Planner",
        Organization,
        [Roles.Sales, Roles.ProjectManager]
    );

    private static readonly TestUser Dev = new(
        DemoPeople.Dev,
        "Dev Builder",
        Organization,
        [Roles.Developer]
    );

    [Fact]
    public async Task At_80_and_at_100_percent()
    {
        await using var sales = new SalesHost(
            await infrastructure.CreateDatabaseAsync(SalesHost.Database),
            infrastructure,
            "Testing"
        );
        await using var operations = new OperationsHost(
            await infrastructure.CreateDatabaseAsync(OperationsHost.Database),
            infrastructure,
            "Testing",
            OperationsHost.WithDemoPeople
        );
        using var seller = sales.CreateClientFor(Pat);
        using var manager = operations.CreateClientFor(Pat);
        using var developer = operations.CreateClientFor(Dev);
        var id = await seller.WinAsync("Acme");
        await StartAsync(manager, id);

        // 220 of 260 hours.
        await WorkAsync(developer, manager, id, month: 3, days: 10, hoursADay: 22);
        var first = Assert.Single(await FollowUpsAsync(seller, id, 1));
        Assert.Equal("PhoneCall", first.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("scheduledBy").ValueKind);
        Assert.Equal(
            "Online shop: 84.6% of the sold hours are used (220 of 260). Talk about extending the contract.",
            first.GetProperty("note").GetString()
        );

        // 265 of 260.
        await WorkAsync(developer, manager, id, month: 4, days: 3, hoursADay: 15);
        var second = (await FollowUpsAsync(seller, id, 2))[1];
        Assert.StartsWith("Online shop: 101.9%", second.GetProperty("note").GetString());

        await Eventually.AssertAsync(async () =>
        {
            var report = await manager.GetFromJsonAsync<JsonElement>("/api/reports/project-budget");
            var row = Assert.Single(report.GetProperty("content").EnumerateArray());
            Assert.Equal(id, row.GetProperty("id").GetGuid());
            Assert.Equal(265, row.GetProperty("usedHours").GetDecimal());
            Assert.Equal(101.9m, row.GetProperty("usedPercent").GetDecimal());
            Assert.Equal(47_700, row.GetProperty("usedValue").GetDecimal());
        });

        // The opportunity is closed, and still the salesperson can tick the call off.
        var done = await seller.PostAsync(
            $"/api/sales/opportunities/{id}/follow-ups/{first.GetProperty("id").GetGuid()}/complete",
            null
        );
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
    }

    [Fact]
    public async Task Even_when_sales_is_stopped_at_that_moment()
    {
        var salesDatabase = await infrastructure.CreateDatabaseAsync("sales_stopped");
        await using var operations = new OperationsHost(
            await infrastructure.CreateDatabaseAsync("operations_alone"),
            infrastructure,
            "Testing",
            OperationsHost.WithDemoPeople
        );
        using var manager = operations.CreateClientFor(Pat);
        using var developer = operations.CreateClientFor(Dev);
        Guid id;
        await using (var sales = new SalesHost(salesDatabase, infrastructure, "Testing"))
        {
            using var seller = sales.CreateClientFor(Pat);
            id = await seller.WinAsync("Acme");
            await StartAsync(manager, id);
        }

        await WorkAsync(developer, manager, id, month: 3, days: 10, hoursADay: 22);

        await using var restarted = new SalesHost(salesDatabase, infrastructure, "Testing");
        using var again = restarted.CreateClientFor(Pat);
        Assert.Single(await FollowUpsAsync(again, id, 1));
    }

    private static async Task StartAsync(HttpClient manager, Guid id)
    {
        var project = $"/api/delivery/projects/{id}";
        await Eventually.AssertAsync(
            async () => (await manager.GetAsync(project)).EnsureSuccessStatusCode(),
            TimeSpan.FromSeconds(30)
        );
        await PostAsync(manager, $"{project}/manager", new { managerId = Pat.Id });
        await PostAsync(manager, $"{project}/start");
        await PostAsync(
            manager,
            $"{project}/team",
            new
            {
                userId = Dev.Id,
                workTypes = new[] { "Development" },
                from = "2026-01-01",
            }
        );
    }

    /// <summary>A month of 2026: booked, sent and approved.</summary>
    private static async Task WorkAsync(
        HttpClient developer,
        HttpClient manager,
        Guid project,
        int month,
        int days,
        decimal hoursADay
    )
    {
        for (var day = 1; day <= days; day++)
            await PostAsync(
                developer,
                "/api/timesheets/entries",
                new
                {
                    projectId = project,
                    day = new DateOnly(2026, month, day),
                    workType = "Development",
                    hours = hoursADay,
                    description = "Basket",
                }
            );
        var sent = await PostAsync(developer, $"/api/timesheets/2026/{month}/submit");
        var timesheet = sent.GetProperty("timesheetId").GetGuid();
        await PostAsync(
            manager,
            $"/api/timesheets/to-approve/{timesheet}/projects/{project}/approve",
            new { submission = 1 }
        );
    }

    private static async Task<IReadOnlyList<JsonElement>> FollowUpsAsync(
        HttpClient seller,
        Guid opportunity,
        int count
    )
    {
        IReadOnlyList<JsonElement> followUps = [];
        await Eventually.AssertAsync(
            async () =>
            {
                var details = await seller.GetFromJsonAsync<JsonElement>(
                    $"/api/sales/opportunities/{opportunity}"
                );
                followUps = [.. details.GetProperty("followUps").EnumerateArray()];
                Assert.Equal(count, followUps.Count);
            },
            TimeSpan.FromSeconds(30)
        );
        return followUps;
    }

    private static async Task<JsonElement> PostAsync(
        HttpClient client,
        string path,
        object? body = null
    )
    {
        var response = await client.PostAsJsonAsync(path, body);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {response.StatusCode}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
