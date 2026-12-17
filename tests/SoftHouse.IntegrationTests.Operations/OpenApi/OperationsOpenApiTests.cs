using System.Net;
using SoftHouse.IntegrationTests.Shared.Hosts;
using SoftHouse.IntegrationTests.Shared.OpenApi;

namespace SoftHouse.IntegrationTests.Operations.OpenApi;

/// <summary>
/// The real host in Production, on a real database and broker: the document the gateway and the front end's client
/// generator (orval) read.
/// </summary>
public sealed class OperationsOpenApiTests(ProductionOperationsHostFixture fixture)
    : IClassFixture<ProductionOperationsHostFixture>
{
    private const string DocumentPath = "/openapi/v1.json";

    [Fact]
    public async Task Document_is_served_in_production_without_a_token()
    {
        var response = await fixture.Host.CreateClient().GetAsync(DocumentPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Host_is_ready_on_its_test_database_and_broker()
    {
        var response = await fixture.Host.CreateClient().GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Every_operation_has_its_own_operation_id()
    {
        var document = await OpenApiDocument.ReadAsync(fixture.Host.CreateClient(), DocumentPath);

        Assert.Empty(document.WithoutOperationId);
        Assert.Empty(document.DuplicateOperationIds);
    }

    [Fact]
    public async Task Document_declares_the_bearer_scheme()
    {
        var document = await OpenApiDocument.ReadAsync(fixture.Host.CreateClient(), DocumentPath);

        var bearer = document
            .Root.GetProperty("components")
            .GetProperty("securitySchemes")
            .GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
    }
}
