using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;

namespace SoftHouse.Hosting.OpenApi;

public static class SetupApiDocs
{
    /// <summary>
    /// The host's OpenAPI document, shaped for a generated client (orval): enums by name, the Bearer scheme, and a
    /// token requirement on every operation that does not open itself.
    /// </summary>
    public static void AddAppOpenApi(this IServiceCollection services)
    {
        // Enums by name in requests, responses and the document: "Development", not 2 - so a generated client gets a
        // union of names, and a reordered enum never changes what a stored or sent value means.
        services.Configure<JsonOptions>(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())
        );

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            options.AddOperationTransformer<BearerRequirementTransformer>();
        });
    }

    /// <summary>
    /// <c>/openapi/v1.json</c> in every environment, without a token: the gateway serves it to Scalar and the front
    /// end generates its client from it. The document lists the API; it grants nothing - every operation still needs
    /// its token.
    /// </summary>
    public static void MapApiDocs(this WebApplication app) => app.MapOpenApi().AllowAnonymous();
}
