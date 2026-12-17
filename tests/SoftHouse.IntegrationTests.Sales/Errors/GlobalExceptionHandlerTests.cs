using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JasperFx;
using JasperFx.Events;
using Marten.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using SoftHouse.Hosting.Errors;
using SoftHouse.SharedKernel.Exceptions;

namespace SoftHouse.IntegrationTests.Sales.Errors;

/// <summary>
/// The shared exception handler on a real ASP.NET Core pipeline, without a database: every exception a module or
/// Marten throws comes back with the status the caller can act on, as ProblemDetails.
/// </summary>
public sealed class GlobalExceptionHandlerTests
{
    private const string Production = "Production";
    private const string Development = "Development";

    private static readonly Dictionary<string, Func<Exception>> Exceptions = new()
    {
        ["invalid-value"] = () => new InvalidValueException("Hourly rate must be positive."),
        ["business-rule"] = () =>
            new BusinessRuleException("Only the latest offer version can be accepted."),
        ["argument"] = () => new ArgumentException("Page size must be positive."),
        ["authorization"] = () => new AuthorizationException("The token names no user."),
        ["forbidden"] = () =>
            new ForbiddenException("Only the owner or a sales manager can change it."),
        ["organization"] = () => new OrganizationAccessDeniedException(),
        ["not-found"] = () =>
            new NotFoundException(
                "Opportunity",
                Guid.Parse("7d4f9b1e-0c2a-4d38-9a51-3b6e2f8c1a07")
            ),
        ["conflict"] = () => new ConflictException("The opportunity is already won."),
        ["concurrency"] = () => new ConcurrencyException(typeof(object), Guid.NewGuid()),
        ["stream-locked"] = () => new StreamLockedException(Guid.NewGuid(), null),
        ["unexpected"] = () =>
            new InvalidOperationException("Npgsql pool exhausted on host db-internal-7"),
    };

    [Theory]
    [InlineData("invalid-value", 400, "Invalid value", "Hourly rate must be positive.")]
    [InlineData(
        "business-rule",
        400,
        "Business rule",
        "Only the latest offer version can be accepted."
    )]
    [InlineData("argument", 400, "Invalid argument", "Page size must be positive.")]
    [InlineData("authorization", 401, "Authentication failed", "The token names no user.")]
    [InlineData("forbidden", 403, "Forbidden", "Only the owner or a sales manager can change it.")]
    [InlineData(
        "organization",
        403,
        OrganizationAccessDeniedException.ProblemTitle,
        OrganizationAccessDeniedException.ProblemMessage
    )]
    [InlineData(
        "not-found",
        404,
        "Not found",
        "Opportunity 7d4f9b1e-0c2a-4d38-9a51-3b6e2f8c1a07 was not found."
    )]
    [InlineData("conflict", 409, "Conflict", "The opportunity is already won.")]
    [InlineData("concurrency", 409, "Conflict", GlobalExceptionHandler.ConcurrentChangeMessage)]
    [InlineData("stream-locked", 409, "Conflict", GlobalExceptionHandler.ConcurrentChangeMessage)]
    [InlineData("unexpected", 500, "Internal server error", "An unexpected error occurred.")]
    public async Task Exception_becomes_problem_details_with_its_status(
        string exception,
        int status,
        string title,
        string detail
    )
    {
        await using var app = await StartAsync(Production);

        var response = await app.GetTestClient().GetAsync($"/throw/{exception}");

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await ReadAsync(response);
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        Assert.Equal(title, problem.GetProperty("title").GetString());
        Assert.Equal(detail, problem.GetProperty("detail").GetString());
        Assert.Equal(
            Exceptions[exception]().GetType().Name,
            problem.GetProperty("type").GetString()
        );
        Assert.False(problem.TryGetProperty("exception", out _));
    }

    [Fact]
    public async Task Validation_lists_every_message()
    {
        await using var app = await StartAsync(Production);

        var response = await app.GetTestClient().GetAsync("/validation");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadAsync(response);
        Assert.Equal(BadRequestDetails.ValidationTitle, problem.GetProperty("title").GetString());
        Assert.Equal(
            ["Title is required.", "Hourly rate must be positive."],
            problem.GetProperty("validationErrors").EnumerateArray().Select(x => x.GetString())
        );
        Assert.False(problem.TryGetProperty("fieldErrors", out _));
    }

    [Fact]
    public async Task Validation_with_fields_keys_the_messages_by_field()
    {
        await using var app = await StartAsync(Production);

        var response = await app.GetTestClient().GetAsync("/validation/fields");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadAsync(response);
        Assert.Equal(
            ["Title is required."],
            problem.GetProperty("validationErrors").EnumerateArray().Select(x => x.GetString())
        );
        Assert.Equal(
            "Title is required.",
            problem.GetProperty("fieldErrors").GetProperty("title")[0].GetString()
        );
    }

    [Fact]
    public async Task Unreadable_body_is_a_bad_request()
    {
        await using var app = await StartAsync(Development);

        var response = await app.GetTestClient()
            .PostAsync(
                "/body",
                new StringContent("{not json", System.Text.Encoding.UTF8, "application/json")
            );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Invalid request",
            (await ReadAsync(response)).GetProperty("title").GetString()
        );
    }

    [Fact]
    public async Task Locally_an_unexpected_error_shows_what_happened()
    {
        await using var app = await StartAsync(Development);

        var problem = await ReadAsync(await app.GetTestClient().GetAsync("/throw/unexpected"));

        Assert.Equal(
            "Npgsql pool exhausted on host db-internal-7",
            problem.GetProperty("detail").GetString()
        );
        Assert.Contains("InvalidOperationException", problem.GetProperty("exception").GetString());
    }

    [Fact]
    public async Task Locally_a_concurrency_conflict_shows_martens_message()
    {
        await using var app = await StartAsync(Development);

        var problem = await ReadAsync(await app.GetTestClient().GetAsync("/throw/concurrency"));

        Assert.NotEqual(
            GlobalExceptionHandler.ConcurrentChangeMessage,
            problem.GetProperty("detail").GetString()
        );
    }

    [Fact]
    public async Task Every_answer_carries_the_bare_trace_id()
    {
        using var listener = ListenToAllActivities();
        await using var app = await StartAsync(Production);

        var problem = await ReadAsync(await app.GetTestClient().GetAsync("/throw/not-found"));

        // 32 hex characters: the W3C trace id alone, not "00-<trace>-<span>-01".
        Assert.Matches("^[0-9a-f]{32}$", problem.GetProperty("traceId").GetString());
    }

    private static async Task<WebApplication> StartAsync(string environment)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = environment }
        );
        builder.WebHost.UseTestServer();
        builder.Services.AddSoftHouseProblemDetails();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.MapGet("/throw/{name}", (string name) => Results.Ok(Throw(Exceptions[name]())));
        app.MapGet("/validation", () =>
            Results.Ok(
                Throw(
                    new ValidationException(["Title is required.", "Hourly rate must be positive."])
                )
            )
        );
        app.MapGet("/validation/fields", () =>
            Results.Ok(
                Throw(
                    new ValidationException(
                        new Dictionary<string, IReadOnlyList<string>>
                        {
                            ["title"] = ["Title is required."],
                        }
                    )
                )
            )
        );
        app.MapPost("/body", (Dictionary<string, int> body) => Results.Ok(body));

        await app.StartAsync();
        return app;
    }

    private static object Throw(Exception exception) => throw exception;

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>The test host has no OpenTelemetry; a listener makes ASP.NET Core start the request activity.</summary>
    private static ActivityListener ListenToAllActivities()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }
}
