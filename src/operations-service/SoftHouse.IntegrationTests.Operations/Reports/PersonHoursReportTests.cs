using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Operations.Timesheets;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Operations.Reports;

/// <summary>The report over HTTP; how approvals and corrections change it is in the persistence tests.</summary>
public sealed class PersonHoursReportTests(OperationsHostFixture fixture)
    : TimesheetsTestBase(fixture)
{
    private const string Report = "/api/reports/person-hours";

    [Fact]
    public async Task Shows_who_booked_how_much_in_the_month_and_on_what()
    {
        using var client = Host.CreateClientFor(DemoUsers.Dev);
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        using var stranger = Host.CreateClientFor(TestUser.With(Roles.ProjectManager));
        var first = await StartProjectAsync();
        var second = await StartProjectAsync();
        await LogAsync(client, first, "2026-07-01", 8);
        await LogAsync(client, first, "2026-07-02", 2.5m);
        await LogAsync(client, second, "2026-07-31", 4);
        await LogAsync(client, second, "2026-08-03", 1);

        JsonElement row = default;
        await Eventually.AssertAsync(async () =>
        {
            row = Assert.Single(await RowsAsync(manager, "2026/7"));
            Assert.Equal(14.5m, row.GetProperty("bookedHours").GetDecimal());
        });
        Assert.Equal(DemoUsers.Dev.Id, row.GetProperty("personId").GetGuid());
        Assert.Equal("Dev Builder", row.GetProperty("personName").GetString());
        Assert.Equal("Open", row.GetProperty("status").GetString());
        Assert.Equal(0, row.GetProperty("approvedHours").GetDecimal());
        Assert.Equal(
            new Dictionary<Guid, decimal> { [first] = 10.5m, [second] = 4 },
            row.GetProperty("projects")
                .EnumerateArray()
                .ToDictionary(
                    project => project.GetProperty("projectId").GetGuid(),
                    project => project.GetProperty("bookedHours").GetDecimal()
                )
        );

        Assert.Empty(await RowsAsync(manager, "2026/7?page=2"));
        Assert.Empty(await RowsAsync(stranger, "2026/7"));
    }

    [Fact]
    public async Task Shows_who_could_have_booked_hours_but_did_not()
    {
        using var manager = Host.CreateClientFor(DemoUsers.Pat);
        using var stranger = Host.CreateClientFor(TestUser.With(Roles.ProjectManager));
        var project = await StartProjectAsync();

        JsonElement row = default;
        await Eventually.AssertAsync(async () =>
        {
            row = Assert.Single(await RowsAsync(manager, "2026/5"));
            Assert.Contains(project, ProjectsOf(row));
        });
        Assert.Equal("Dev Builder", row.GetProperty("personName").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("status").ValueKind);
        Assert.Equal(0, row.GetProperty("bookedHours").GetDecimal());
        Assert.Empty(await RowsAsync(manager, "2026/5?page=2"));
        Assert.Empty(await RowsAsync(stranger, "2026/5"));
        // Before anybody was on the team, and a month nobody can book in yet.
        Assert.Empty(await RowsAsync(manager, "2025/12"));
        Assert.Empty(await RowsAsync(manager, $"{DateTime.UtcNow.AddMonths(2):yyyy/M}"));

        // Nothing can be booked on a closed project any more.
        var closed = await manager.PostAsync($"/api/delivery/projects/{project}/close", null);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        await Eventually.AssertAsync(async () =>
            Assert.DoesNotContain(await RowsAsync(manager, "2026/5"), person =>
                ProjectsOf(person).Contains(project)
            )
        );
    }

    [Theory]
    [InlineData(Roles.Developer)]
    [InlineData(Roles.Sales)]
    [InlineData(Roles.SalesManager)]
    public async Task Only_project_managers_see_it(string role)
    {
        using var client = Host.CreateClientFor(TestUser.With(role));

        var response = await client.GetAsync($"{Report}/2026/7");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static IReadOnlyList<Guid> ProjectsOf(JsonElement person) =>
        [
            .. person
                .GetProperty("projects")
                .EnumerateArray()
                .Select(project => project.GetProperty("projectId").GetGuid()),
        ];

    private static async Task<IReadOnlyList<JsonElement>> RowsAsync(HttpClient client, string month)
    {
        var report = await client.GetFromJsonAsync<JsonElement>($"{Report}/{month}");
        return [.. report.GetProperty("content").EnumerateArray()];
    }
}
