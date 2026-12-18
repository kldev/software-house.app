using SoftHouse.IntegrationTests.Shared.OpenApi;

namespace SoftHouse.IntegrationTests.Gateway;

/// <summary>The gateway's own document (the demo token): named operations, for the front end's generated client.</summary>
public sealed class GatewayOpenApiTests
{
    [Fact]
    public async Task Every_operation_has_its_own_operation_id()
    {
        await using var gateway = new GatewayFactory(
            FakeHost.UnusedAddress(),
            FakeHost.UnusedAddress()
        );
        var document = await OpenApiDocument.ReadAsync(
            gateway.CreateClient(),
            "/openapi/gateway.json"
        );

        Assert.NotEmpty(document.Operations);
        Assert.Empty(document.WithoutOperationId);
        Assert.Empty(document.DuplicateOperationIds);
    }
}
