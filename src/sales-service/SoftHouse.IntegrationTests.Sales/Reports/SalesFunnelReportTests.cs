using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Reports;

/// <summary>The report over HTTP; how events get into it is in the persistence tests.</summary>
public sealed class SalesFunnelReportTests(SalesHostFixture fixture)
    : IClassFixture<SalesHostFixture>
{
    private const string Path = "/api/sales/reports/funnel";

    [Fact]
    public async Task Shows_the_organizations_opportunities_opened_in_the_period()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.SalesManager));
        using var stranger = fixture.Host.CreateClientFor(TestUser.With(Roles.SalesManager));
        var registered = await PostAsync(client, "clients", new { name = "Acme" });
        var clientId = registered.GetProperty("clientId").GetGuid();
        await OpenAsync(client, clientId, 25_000, "PLN");
        await OpenAsync(client, clientId, 4_000, "EUR");
        var lost = await OpenAsync(client, clientId, 9_000, "PLN");
        await PostAsync(
            client,
            $"opportunities/{lost}/stage",
            new { from = "Lead", to = "Proposal" }
        );
        await PostAsync(client, $"opportunities/{lost}/lose", new { reason = "Too expensive" });

        await Eventually.AssertAsync(async () =>
        {
            var funnel = await ReadAsync(client);
            Assert.Equal((3, 0, 1), Totals(funnel));
            Assert.Equal(0, funnel.GetProperty("winRate").GetDecimal());
        });
        var stages = (await ReadAsync(client)).GetProperty("stages").EnumerateArray().ToList();
        Assert.Equal(
            [
                ("Lead", 3, 2, 0),
                ("Qualified", 1, 0, 0),
                ("Proposal", 1, 0, 1),
                ("Negotiation", 0, 0, 0),
                ("Won", 0, 0, 0),
            ],
            stages.Select(stage =>
                (
                    stage.GetProperty("stage").GetString(),
                    stage.GetProperty("reached").GetInt32(),
                    stage.GetProperty("current").GetInt32(),
                    stage.GetProperty("lostAfter").GetInt32()
                )
            )
        );
        Assert.Equal(
            [("EUR", 4_000m), ("PLN", 25_000m)],
            stages[0]
                .GetProperty("values")
                .EnumerateArray()
                .Select(value =>
                    (
                        value.GetProperty("currency").GetString(),
                        value.GetProperty("value").GetDecimal()
                    )
                )
                .Order()
        );

        Assert.Equal((3, 0, 1), Totals(await ReadAsync(client, DateTimeOffset.UtcNow.AddDays(-1))));
        // An offset other than UTC is an instant like any other.
        var tomorrow = DateTimeOffset.UtcNow.AddDays(1).ToOffset(TimeSpan.FromHours(2));
        Assert.Equal((0, 0, 0), Totals(await ReadAsync(client, tomorrow)));
        Assert.Equal((0, 0, 0), Totals(await ReadAsync(stranger)));
    }

    [Theory]
    [InlineData(Roles.Sales)]
    [InlineData(Roles.ProjectManager)]
    [InlineData(Roles.Developer)]
    public async Task Only_sales_managers_see_it(string role)
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(role));

        var response = await client.GetAsync(Path);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static (int Opened, int Won, int Lost) Totals(JsonElement funnel) =>
        (
            funnel.GetProperty("opened").GetInt32(),
            funnel.GetProperty("won").GetInt32(),
            funnel.GetProperty("lost").GetInt32()
        );

    private static Task<JsonElement> ReadAsync(
        HttpClient client,
        DateTimeOffset? openedFrom = null
    ) =>
        client.GetFromJsonAsync<JsonElement>(
            openedFrom is null
                ? Path
                : $"{Path}?openedFrom={Uri.EscapeDataString(openedFrom.Value.ToString("O"))}"
        );

    private static async Task<Guid> OpenAsync(
        HttpClient client,
        Guid clientId,
        decimal estimatedValue,
        string currency
    )
    {
        var opened = await PostAsync(
            client,
            "opportunities",
            new
            {
                title = "Online shop",
                clientId,
                serviceKind = "WebApplication",
                estimatedValue,
                currency,
            }
        );
        return opened.GetProperty("opportunityId").GetGuid();
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string path, object body)
    {
        var response = await client.PostAsJsonAsync($"/api/sales/{path}", body);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {response.StatusCode}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
