using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SoftHouse.Hosting.Health;
using SoftHouse.IntegrationTests.Shared;
using SoftHouse.IntegrationTests.Shared.Auth;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.SharedKernel.Security;

namespace SoftHouse.IntegrationTests.Sales.Hosts;

/// <summary>A projection that cannot write is reported, by name, and the host keeps working.</summary>
public sealed class ProjectionsHealthTests(ProjectionsHealthTests.Fixture fixture)
    : IClassFixture<ProjectionsHealthTests.Fixture>
{
    private static readonly TimeSpan Retries = TimeSpan.FromSeconds(40);

    [Fact]
    public async Task Reports_a_stopped_projection_until_it_catches_up()
    {
        using var client = fixture.Host.CreateClientFor(TestUser.With(Roles.SalesManager));
        await RegisterClientAsync(client, "Acme");
        await Eventually.AssertAsync(async () => Assert.Single(await ClientsAsync(client)));
        Assert.Equal((HttpStatusCode.OK, "Healthy"), await ProjectionsAsync(client));

        await ExecuteAsync(
            """
            CREATE FUNCTION public.refuse() RETURNS trigger LANGUAGE plpgsql
                AS $$ BEGIN RAISE EXCEPTION 'refused by the test'; END $$;
            CREATE TRIGGER refuse BEFORE INSERT OR UPDATE ON sales.mt_doc_clientprojection
                FOR EACH ROW EXECUTE FUNCTION public.refuse();
            """
        );
        await RegisterClientAsync(client, "Globex");

        await Eventually.AssertAsync(
            async () =>
            {
                var (status, reason) = await ProjectionsAsync(client);
                Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
                Assert.Contains("ClientProjection", reason);
            },
            Retries
        );
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);

        await ExecuteAsync("DROP TRIGGER refuse ON sales.mt_doc_clientprojection");

        await Eventually.AssertAsync(
            async () =>
            {
                Assert.Equal((HttpStatusCode.OK, "Healthy"), await ProjectionsAsync(client));
                Assert.Equal(2, (await ClientsAsync(client)).Count);
            },
            Retries
        );
    }

    private static async Task<(HttpStatusCode Status, string Reason)> ProjectionsAsync(
        HttpClient client
    )
    {
        var response = await client.GetAsync("/health/projections");
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task RegisterClientAsync(HttpClient client, string name) =>
        (
            await client.PostAsJsonAsync("/api/sales/clients", new { name })
        ).EnsureSuccessStatusCode();

    private static async Task<IReadOnlyList<JsonElement>> ClientsAsync(HttpClient client)
    {
        var slice = await client.GetFromJsonAsync<JsonElement>("/api/sales/clients");
        return [.. slice.GetProperty("content").EnumerateArray()];
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = fixture
            .Host.Services.GetRequiredService<NpgsqlDataSource>()
            .CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    public sealed class Fixture : SalesHostFixture
    {
        protected override SalesHost CreateHost(
            string connectionString,
            TestInfrastructure infrastructure,
            string environment
        ) =>
            new(
                connectionString,
                infrastructure,
                environment,
                new Dictionary<string, string?>
                {
                    [HealthEndpoints.ProjectionStandstillKey] = "00:00:01",
                }
            );
    }
}
