using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using SoftHouse.Hosting.OpenApi;
using SoftHouse.IntegrationTests.Shared.OpenApi;

namespace SoftHouse.IntegrationTests.Sales.OpenApi;

/// <summary>
/// The shared OpenAPI setup on a TestServer with sample endpoints, no database: what every host's document looks
/// like once it has endpoints.
/// </summary>
public sealed class ApiDocsSetupTests
{
    private enum Stage
    {
        Lead,
        Qualified,
        Won,
    }

    private sealed record StageView(Stage Stage);

    [Fact]
    public async Task Enum_is_a_string_with_its_names_in_the_document()
    {
        await using var app = await StartAsync();
        var document = await OpenApiDocument.ReadAsync(app.GetTestClient(), "/openapi/v1.json");

        var schema = document
            .Root.GetProperty("components")
            .GetProperty("schemas")
            .GetProperty("Stage");

        Assert.Equal(
            ["Lead", "Qualified", "Won"],
            schema.GetProperty("enum").EnumerateArray().Select(x => x.GetString())
        );
    }

    [Fact]
    public async Task Enum_travels_by_name_in_json()
    {
        await using var app = await StartAsync();
        var client = app.GetTestClient();

        var read = await client.GetFromJsonAsync<JsonElement>("/stage");
        var written = await client.PostAsJsonAsync("/stage", new { stage = "Qualified" });

        Assert.Equal("Won", read.GetProperty("stage").GetString());
        Assert.Equal(
            "Qualified",
            (await written.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("stage")
                .GetString()
        );
    }

    [Fact]
    public async Task Closed_operation_requires_the_bearer_token_and_an_open_one_does_not()
    {
        await using var app = await StartAsync();
        var document = await OpenApiDocument.ReadAsync(app.GetTestClient(), "/openapi/v1.json");
        var paths = document.Root.GetProperty("paths");

        var closed = paths.GetProperty("/stage").GetProperty("get");
        var open = paths.GetProperty("/open").GetProperty("get");

        Assert.True(closed.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.False(open.TryGetProperty("security", out _));
    }

    [Fact]
    public async Task The_check_names_an_operation_without_an_id()
    {
        await using var app = await StartAsync(withUnnamed: true);
        var document = await OpenApiDocument.ReadAsync(app.GetTestClient(), "/openapi/v1.json");

        Assert.Equal(["GET /no-name"], document.WithoutOperationId);
    }

    [Fact]
    public void The_check_names_a_shared_id()
    {
        // ASP.NET Core refuses two endpoints with one name, but an id set by hand in a transformer is not checked.
        using var json = JsonDocument.Parse(
            """
            {
              "paths": {
                "/a": { "get": { "operationId": "Same" } },
                "/b": { "post": { "operationId": "Same" } }
              }
            }
            """
        );

        var document = new OpenApiDocument(json.RootElement.Clone());

        Assert.Equal(["Same: GET /a, POST /b"], document.DuplicateOperationIds);
    }

    private static async Task<WebApplication> StartAsync(bool withUnnamed = false)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Production" }
        );
        builder.WebHost.UseTestServer();
        builder.Services.AddAppOpenApi();

        var app = builder.Build();
        app.MapApiDocs();
        app.MapGet("/stage", () => new StageView(Stage.Won)).WithName("ReadStage");
        app.MapPost("/stage", (StageView view) => view).WithName("WriteStage");
        app.MapGet("/open", () => "ok").WithName("Open").AllowAnonymous();
        if (withUnnamed)
            app.MapGet("/no-name", () => "ok");

        await app.StartAsync();
        return app;
    }
}
