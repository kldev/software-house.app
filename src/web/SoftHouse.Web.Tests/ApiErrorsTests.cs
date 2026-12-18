using Microsoft.Kiota.Abstractions;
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

        Assert.Equal(refused.ValidationErrors, ApiErrors.Describe(refused));
    }

    [Fact]
    public void A_refusal_is_shown_in_the_words_of_the_api()
    {
        var conflict = new ProblemDetails
        {
            ResponseStatusCode = 409,
            Detail = "Already completed.",
        };

        Assert.Equal(["Already completed."], ApiErrors.Describe(conflict));
    }

    [Fact]
    public void A_service_that_is_down_is_said_to_be_down()
    {
        Assert.Equal(
            [ApiErrors.UnreachableMessage],
            ApiErrors.Describe(new HttpRequestException("Connection refused (10.0.0.1:8080)"))
        );
        Assert.Equal(
            [ApiErrors.UnreachableMessage],
            ApiErrors.Describe(new ApiException("x") { ResponseStatusCode = 502 })
        );
    }

    [Fact]
    public void A_bug_is_not_a_failed_call() =>
        Assert.False(ApiErrors.IsFailedCall(new InvalidOperationException()));
}
