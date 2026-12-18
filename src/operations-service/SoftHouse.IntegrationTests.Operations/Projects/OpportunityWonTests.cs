using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.Sales.Contracts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Operations.Projects;

/// <summary>What the host does with messages that come to its queue on a real broker.</summary>
public sealed class OpportunityWonTests(OperationsHostFixture fixture)
    : IClassFixture<OperationsHostFixture>
{
    private const string Path = "/api/delivery/projects";

    [Fact]
    public async Task Plans_a_project_that_only_its_organization_sees()
    {
        var user = TestUser.With(Roles.ProjectManager);
        using var client = fixture.Host.CreateClientFor(user);
        using var stranger = fixture.Host.CreateClientFor(TestUser.With(Roles.ProjectManager));
        var won = SalesMessages.Won(user);

        await fixture.Host.SendAsync(won);

        var project = await client.PlannedProjectAsync(won.OpportunityId);
        Assert.Equal("Online shop", project.GetProperty("name").GetString());
        Assert.Equal("Planned", project.GetProperty("status").GetString());
        Assert.Equal("Acme", project.GetProperty("client").GetProperty("name").GetString());
        Assert.Equal("TimeAndMaterials", project.GetProperty("pricingModel").GetString());
        Assert.Equal(260, project.GetProperty("budgetHours").GetDecimal());
        Assert.Equal(44_400, project.GetProperty("value").GetDecimal());
        Assert.Equal("PLN", project.GetProperty("currency").GetString());
        Assert.Equal(
            [("Development", 200, 180), ("Testing", 60, 140)],
            project
                .GetProperty("budget")
                .EnumerateArray()
                .Select(line =>
                    (
                        line.GetProperty("workType").GetString(),
                        line.GetProperty("hours").GetDecimal(),
                        line.GetProperty("hourlyRate").GetDecimal()
                    )
                )
        );

        var foreign = await stranger.GetAsync($"{Path}/{won.OpportunityId}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task The_same_sale_delivered_many_times_at_once_is_one_project()
    {
        var user = TestUser.With(Roles.ProjectManager);
        using var client = fixture.Host.CreateClientFor(user);
        var won = SalesMessages.Won(user);

        // Each is a new message for the inbox, so only the handler can recognize the sale.
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => fixture.Host.SendAsync(won)));
        await client.PlannedProjectAsync(won.OpportunityId);
        await fixture.Host.SendAsync(won);

        // Every copy is dealt with, none of them as a failure.
        await using var session = fixture
            .Host.Services.GetRequiredService<IDocumentStore>()
            .QuerySession();
        await Eventually.AssertAsync(async () =>
        {
            // ReSharper disable once AccessToDisposedClosure - awaited before the session is disposed
            var handled = await session.QueryAsync<long>(
                "SELECT count(*) FROM messages.wolverine_incoming_envelopes WHERE status = 'Handled' AND message_type = ?",
                OpportunityWon.MessageName
            );
            Assert.True(handled.Single() >= 9, $"{handled.Single()} handled");
        });
        var failed = await session.QueryAsync<long>(
            "SELECT count(*) FROM messages.wolverine_dead_letters"
        );
        Assert.Equal(0, failed.Single());
        Assert.Single(await session.Events.FetchStreamAsync(won.OpportunityId));
    }
}
