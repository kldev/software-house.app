using System.Net;
using System.Text.Json;

namespace SoftHouse.IntegrationTests.Flow;

/// <summary>A sale from the first call to the won opportunity: 200 hours of development and 60 of testing.</summary>
internal static class Sale
{
    public static async Task<Guid> WinAsync(this HttpClient seller, string clientName)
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
