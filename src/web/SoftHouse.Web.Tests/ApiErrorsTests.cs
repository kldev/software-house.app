using System.Text;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Serialization.Json;
using SoftHouse.ApiClient.Sales.Models;
using SoftHouse.Web.Api;

namespace SoftHouse.Web.Tests;

public sealed class ApiErrorsTests
{
    [Fact]
    public void Every_validation_error_is_shown()
    {
        var refused = new BadRequestDetails
        {
            ResponseStatusCode = 400,
            Detail = "Not valid.",
            ValidationErrors = ["Title is required.", "Client is required."],
        };

        Assert.Equal(refused.ValidationErrors, ApiErrors.Describe(refused).Messages);
    }

    [Fact]
    public async Task Messages_about_a_field_are_found_under_its_name()
    {
        const string body = """
            {
              "status": 400,
              "validationErrors": ["Title is required.", "Line 1: hours.", "Too many."],
              "fieldErrors": { "title": ["Title is required."], "lines[0].hours": ["Line 1: hours."] }
            }
            """;
        // As it really comes: read by Kiota, which does not know the names.
        var json = await new JsonParseNodeFactory().GetRootParseNodeAsync(
            "application/json",
            new MemoryStream(Encoding.UTF8.GetBytes(body))
        );

        var refusal = ApiErrors.Describe(
            json.GetObjectValue(BadRequestDetails.CreateFromDiscriminatorValue)
        );

        Assert.Equal(3, refusal.Messages.Count);
        Assert.Equal(2, refusal.Fields.Count);
        Assert.Equal(["Title is required."], refusal.Fields["Title"]);
        Assert.Equal(["Line 1: hours."], refusal.Fields["Lines[0].Hours"]);
    }

    [Fact]
    public void A_refusal_is_shown_in_the_words_of_the_api()
    {
        var conflict = new ProblemDetails
        {
            ResponseStatusCode = 409,
            Detail = "Already completed.",
        };

        Assert.Equal(["Already completed."], ApiErrors.Describe(conflict).Messages);
    }

    [Fact]
    public void A_service_that_is_down_is_said_to_be_down()
    {
        Assert.Equal(
            [ApiErrors.UnreachableMessage],
            ApiErrors
                .Describe(new HttpRequestException("Connection refused (10.0.0.1:8080)"))
                .Messages
        );
        Assert.Equal(
            [ApiErrors.UnreachableMessage],
            ApiErrors.Describe(new ApiException("x") { ResponseStatusCode = 502 }).Messages
        );
    }

    [Fact]
    public void A_bug_is_not_a_failed_call() =>
        Assert.False(ApiErrors.IsFailedCall(new InvalidOperationException()));
}
