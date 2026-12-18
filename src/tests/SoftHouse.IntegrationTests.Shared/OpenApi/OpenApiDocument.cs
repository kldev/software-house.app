using System.Text.Json;

namespace SoftHouse.IntegrationTests.Shared.OpenApi;

/// <summary>
/// Checks of a served OpenAPI document that keep the generated front-end client (orval) readable: every operation
/// named once, so a hook is <c>useOpenOpportunity</c>, not a name glued from the path.
/// </summary>
public sealed class OpenApiDocument(JsonElement root)
{
    private static readonly string[] Methods =
    [
        "get",
        "put",
        "post",
        "delete",
        "patch",
        "head",
        "options",
        "trace",
    ];

    public JsonElement Root { get; } = root;

    private IReadOnlyList<(string Operation, string? OperationId)> Operations =>
        [
            .. Root.TryGetProperty("paths", out var paths)
                ? paths
                    .EnumerateObject()
                    .SelectMany(path =>
                        path.Value.EnumerateObject()
                            .Where(method => Methods.Contains(method.Name))
                            .Select(method =>
                                (
                                    $"{method.Name.ToUpperInvariant()} {path.Name}",
                                    method.Value.TryGetProperty("operationId", out var id)
                                        ? id.GetString()
                                        : null
                                )
                            )
                    )
                : [],
        ];

    /// <summary>Operations with no operationId - in .NET set by <c>.WithName("...")</c> on the endpoint.</summary>
    public IReadOnlyList<string> WithoutOperationId =>
        [
            .. Operations
                .Where(o => string.IsNullOrWhiteSpace(o.OperationId))
                .Select(o => o.Operation),
        ];

    public IReadOnlyList<string> DuplicateOperationIds =>
        [
            .. Operations
                .Where(o => !string.IsNullOrWhiteSpace(o.OperationId))
                .GroupBy(o => o.OperationId)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key}: {string.Join(", ", g.Select(o => o.Operation))}"),
        ];

    public static async Task<OpenApiDocument> ReadAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var json = await JsonDocument.ParseAsync(stream);
        return new OpenApiDocument(json.RootElement.Clone());
    }
}
