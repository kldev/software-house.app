using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Flow;

/// <summary>Both hosts, each with its own database, and one broker between them.</summary>
public sealed class WonOpportunityBecomesProjectTests(TestInfrastructure infrastructure)
    : IClassFixture<TestInfrastructure>
{
    [Fact]
    public async Task Even_when_operations_starts_for_the_first_time_after_the_sale()
    {
        var user = TestUser.With(Roles.Sales, Roles.ProjectManager);
        await using var sales = new SalesHost(
            await infrastructure.CreateDatabaseAsync(SalesHost.Database),
            infrastructure,
            "Testing"
        );
        using var seller = sales.CreateClientFor(user);
        var first = await WinAsync(seller, "First");

        await using var operations = new OperationsHost(
            await infrastructure.CreateDatabaseAsync(OperationsHost.Database),
            infrastructure,
            "Testing"
        );
        using var manager = operations.CreateClientFor(user);
        await AssertPlannedAsync(manager, first, "First");

        var second = await WinAsync(seller, "Second");
        await AssertPlannedAsync(manager, second, "Second");
    }

    private static async Task AssertPlannedAsync(HttpClient manager, Guid id, string client)
    {
        JsonElement project = default;
        await Eventually.AssertAsync(
            async () =>
                project = await manager.GetFromJsonAsync<JsonElement>(
                    $"/api/delivery/projects/{id}"
                ),
            TimeSpan.FromSeconds(30)
        );

        Assert.Equal("Planned", project.GetProperty("status").GetString());
        Assert.Equal(client, project.GetProperty("client").GetProperty("name").GetString());
        Assert.Equal(260, project.GetProperty("budgetHours").GetDecimal());
        Assert.Equal(44_400, project.GetProperty("value").GetDecimal());
    }

    private static async Task<Guid> WinAsync(HttpClient seller, string clientName)
    {
        var client = await PostAsync(seller, "clients", new { name = clientName });
        var opened = await PostAsync(
            seller,
            "opportunities",
            new
            {
                title = "Online shop",
                clientId = client.GetProperty("clientId").GetGuid(),
                serviceKind = "WebApplication",
                estimatedValue = 40_000,
                currency = "PLN",
            }
        );
        var id = opened.GetProperty("opportunityId").GetGuid();
        await PostAsync(
            seller,
            $"opportunities/{id}/offers",
            new
            {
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
        await PostAsync(seller, $"opportunities/{id}/offers/1/accept");
        await PostAsync(seller, $"opportunities/{id}/win");
        return id;
    }

    private static async Task<JsonElement> PostAsync(
        HttpClient client,
        string path,
        object? body = null
    )
    {
        var response = body is null
            ? await client.PostAsync($"/api/sales/{path}", null)
            : await client.PostAsJsonAsync($"/api/sales/{path}", body);
        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created,
            $"{path}: {response.StatusCode}"
        );
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
