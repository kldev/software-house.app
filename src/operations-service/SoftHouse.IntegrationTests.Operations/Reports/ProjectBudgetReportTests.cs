using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Operations.Projects;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Operations.Reports;

/// <summary>The report over HTTP; how hours get into it is in the persistence and the flow tests.</summary>
public sealed class ProjectBudgetReportTests(OperationsHostFixture fixture)
    : IClassFixture<OperationsHostFixture>
{
    private const string Path = "/api/reports/project-budget";

    [Fact]
    public async Task Shows_the_organizations_projects_by_status_pricing_and_page()
    {
        var user = TestUser.With(Roles.SalesManager);
        using var client = fixture.Host.CreateClientFor(user);
        using var stranger = fixture.Host.CreateClientFor(TestUser.With(Roles.ProjectManager));
        var hourly = SalesMessages.Won(user);
        var fixedPrice = SalesMessages.Won(user) with
        {
            PricingModel = PricingModel.FixedPrice,
            Lines = [new(WorkType.Development, 300, null)],
            FixedAmount = 60_000,
            Total = 60_000,
            OccurredAt = hourly.OccurredAt.AddDays(-1),
        };
        await fixture.Host.SendAsync(hourly);
        await fixture.Host.SendAsync(fixedPrice);

        // Nothing is used yet, so the last sold comes first.
        await Eventually.AssertAsync(async () =>
            Assert.Equal(
                [hourly.OpportunityId, fixedPrice.OpportunityId],
                await IdsAsync(client, "")
            )
        );
        Assert.Equal([fixedPrice.OpportunityId], await IdsAsync(client, "?size=1&page=2"));
        Assert.Equal(
            [hourly.OpportunityId],
            await IdsAsync(client, "?pricingModel=TimeAndMaterials")
        );
        Assert.Equal(2, (await IdsAsync(client, "?status=Planned")).Count);
        Assert.Empty(await IdsAsync(client, "?status=Closed"));
        Assert.Empty(await IdsAsync(stranger, ""));

        var row = (await RowsAsync(client, "?pricingModel=FixedPrice")).Single();
        Assert.Equal("Planned", row.GetProperty("status").GetString());
        Assert.Equal("PLN", row.GetProperty("currency").GetString());
        Assert.Equal(300, row.GetProperty("budgetHours").GetDecimal());
        Assert.Equal(60_000, row.GetProperty("value").GetDecimal());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("usedValue").ValueKind);
        var line = Assert.Single(row.GetProperty("lines").EnumerateArray());
        Assert.Equal("Development", line.GetProperty("workType").GetString());
    }

    [Theory]
    [InlineData(Roles.Developer)]
    [InlineData(Roles.Sales)]
    public async Task Only_managers_see_it(string role)
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(role));

        var response = await client.GetAsync(Path);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<IReadOnlyList<JsonElement>> RowsAsync(HttpClient client, string query)
    {
        var report = await client.GetFromJsonAsync<JsonElement>(Path + query);
        return [.. report.GetProperty("content").EnumerateArray()];
    }

    private static async Task<IReadOnlyList<Guid>> IdsAsync(HttpClient client, string query) =>
        [.. (await RowsAsync(client, query)).Select(row => row.GetProperty("id").GetGuid())];
}
