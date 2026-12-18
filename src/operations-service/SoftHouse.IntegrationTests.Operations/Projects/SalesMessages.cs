using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales.Contracts;
using SoftHouse.SharedKernel;
using SoftHouse.SharedKernel.Snapshots;
using Wolverine;

namespace SoftHouse.IntegrationTests.Operations.Projects;

/// <summary>The only way a project comes to this host: a message from Sales.</summary>
internal static class SalesMessages
{
    public static OpportunityWon Won(TestUser user) =>
        new(
            Guid.CreateVersion7(),
            user.OrganizationId.Value,
            "Online shop",
            new ClientSnapshot(Guid.NewGuid(), "Acme", null),
            new UserRef(Guid.NewGuid(), "Seller"),
            1,
            PricingModel.TimeAndMaterials,
            [
                new WonOfferLine(WorkType.Development, 200, 180),
                new WonOfferLine(WorkType.Testing, 60, 140),
            ],
            null,
            Currency.PLN,
            44_400m,
            null,
            DateTimeOffset.UtcNow
        );

    /// <summary>Through the broker, into the queue Sales' messages come to.</summary>
    public static async Task SendAsync(this OperationsHost host, OpportunityWon message)
    {
        await using var scope = host.Services.CreateAsyncScope();
        await scope
            .ServiceProvider.GetRequiredService<IMessageBus>()
            .EndpointFor(new Uri($"rabbitmq://queue/{OpportunityWon.OperationsQueue}"))
            .SendAsync(message);
    }

    /// <summary>The project of this sale, as soon as it is there.</summary>
    public static async Task<JsonElement> PlannedProjectAsync(this HttpClient client, Guid id)
    {
        JsonElement project = default;
        await Eventually.AssertAsync(async () =>
            project = await client.GetFromJsonAsync<JsonElement>($"/api/delivery/projects/{id}")
        );
        return project;
    }
}
