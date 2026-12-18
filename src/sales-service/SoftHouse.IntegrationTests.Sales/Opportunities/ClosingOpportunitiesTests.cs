using System.Net;
using System.Text.Json;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales.Application;
using SoftHouse.Sales.Application.WinOpportunity;
using SoftHouse.Sales.Contracts;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Opportunities;

/// <summary>Closing opportunities over HTTP, and what really arrives in the other host's queue on the broker.</summary>
public sealed class ClosingOpportunitiesTests(SalesHostFixture fixture)
    : IClassFixture<SalesHostFixture>
{
    private const string Path = "/api/sales/opportunities";

    [Fact]
    public async Task Won_is_final_and_reaches_the_queue_of_operations()
    {
        var seller = TestUser.With(Roles.Sales);
        using var client = fixture.Host.CreateClientFor(seller);
        var id = await OpenAsync(client);

        await AssertRefusedAsync(
            await PostAsync(client, id, "win"),
            WinOpportunityHandler.NoAcceptedOfferMessage
        );
        await AcceptOfferAsync(client, id);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, id, "win")).StatusCode);

        await AssertRefusedAsync(
            await PostAsync(client, id, "lose", new { reason = "Changed their mind" }),
            SalesAccess.ClosedMessage
        );
        var details = await client.GetFromJsonAsync<JsonElement>($"{Path}/{id}");
        Assert.Equal("Won", details.GetProperty("stage").GetString());
        Assert.Equal(JsonValueKind.String, details.GetProperty("closedAt").ValueKind);
        await AssertListedAsync(client, id, "Won");

        var message = Assert.Single(await SentUntilAsync(id));
        Assert.Equal("sales.opportunity-won", message.Name);
        var won = message.Body.Deserialize<OpportunityWon>(JsonSerializerOptions.Web);
        Assert.NotNull(won);
        Assert.Equal(id, won.OpportunityId);
        Assert.Equal(seller.OrganizationId.Value, won.OrganizationId);
        Assert.Equal("Online shop", won.Title);
        Assert.Equal("0000000000", won.Client.TaxId);
        Assert.Equal(seller.Id, won.Salesperson.Id);
        Assert.Equal(
            [
                new WonOfferLine(WorkType.Development, 200, 180),
                new WonOfferLine(WorkType.Testing, 60, 140),
            ],
            won.Lines
        );
        Assert.Equal((44_400m, Currency.PLN), (won.Total, won.Currency));
    }

    [Fact]
    public async Task Lost_keeps_its_reason_and_tells_nobody()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var lost = await OpenAsync(client);
        await AcceptOfferAsync(client, lost);

        var response = await PostAsync(client, lost, "lose", new { reason = "Too expensive" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertRefusedAsync(await PostAsync(client, lost, "win"), SalesAccess.ClosedMessage);
        var details = await client.GetFromJsonAsync<JsonElement>($"{Path}/{lost}");
        Assert.Equal("Lost", details.GetProperty("stage").GetString());
        Assert.Equal("Too expensive", details.GetProperty("lostReason").GetString());
        await AssertListedAsync(client, lost, "Lost");

        // One won afterwards marks the end: anything sent for the lost one would have come before it.
        var won = await OpenAsync(client, "Second");
        await AcceptOfferAsync(client, won);
        await PostAsync(client, won, "win");
        Assert.DoesNotContain(await SentUntilAsync(won), m => IdOf(m) == lost);
    }

    [Fact]
    public async Task Of_simultaneous_wins_one_succeeds_and_one_message_is_sent()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.Sales));
        var id = await OpenAsync(client);
        await AcceptOfferAsync(client, id);

        // ReSharper disable once AccessToDisposedClosure - every request is awaited before the client is disposed
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => PostAsync(client, id, "win"))
        );

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
            await AssertRefusedAsync(refused, SalesAccess.ClosedMessage);

        var marker = await OpenAsync(client, "Second");
        await AcceptOfferAsync(client, marker);
        await PostAsync(client, marker, "win");
        Assert.Single(await SentUntilAsync(marker), m => IdOf(m) == id);
    }

    /// <summary>Everything taken from the queue up to and including the message about this opportunity.</summary>
    private async Task<IReadOnlyList<SentMessage>> SentUntilAsync(Guid opportunityId)
    {
        var sent = new List<SentMessage>();
        await Eventually.AssertAsync(async () =>
        {
            sent.AddRange(
                await fixture.Infrastructure.TakeMessagesAsync(OpportunityWon.OperationsQueue)
            );
            Assert.Contains(sent, m => IdOf(m) == opportunityId);
        });
        return sent;
    }

    private static Guid IdOf(SentMessage message) =>
        message.Body.GetProperty("opportunityId").GetGuid();

    private static async Task<Guid> OpenAsync(HttpClient client, string clientName = "Acme")
    {
        var registered = await client.PostAsJsonAsync(
            "/api/sales/clients",
            new { name = clientName, taxId = clientName == "Acme" ? "000-000-00-00" : null }
        );
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var opened = await client.PostAsJsonAsync(
            Path,
            new
            {
                title = "Online shop",
                clientId = (await ReadAsync(registered)).GetProperty("clientId").GetGuid(),
                serviceKind = "WebApplication",
                estimatedValue = 40_000,
                currency = "PLN",
            }
        );
        Assert.Equal(HttpStatusCode.Created, opened.StatusCode);
        return (await ReadAsync(opened)).GetProperty("opportunityId").GetGuid();
    }

    private static async Task AcceptOfferAsync(HttpClient client, Guid id)
    {
        var drafted = await PostAsync(
            client,
            id,
            "offers",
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
        Assert.Equal(HttpStatusCode.Created, drafted.StatusCode);
        var accepted = await PostAsync(client, id, "offers/1/accept");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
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

    private static Task AssertListedAsync(HttpClient client, Guid id, string stage) =>
        Eventually.AssertAsync(async () =>
        {
            var list = await client.GetFromJsonAsync<JsonElement>($"{Path}?stage={stage}");
            var row = Assert.Single(list.GetProperty("content").EnumerateArray());
            Assert.Equal(id, row.GetProperty("id").GetGuid());
        });

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await ReadAsync(response)).GetProperty("detail").GetString());
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
