using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace SoftHouse.Hosting.Errors;

public static class EndpointErrors
{
    /// <summary>
    /// The errors every endpoint of the API can answer with, as <see cref="GlobalExceptionHandler"/> writes them -
    /// so the OpenAPI document and a generated client know their shape.
    /// </summary>
    public static RouteHandlerBuilder ProducesStandardErrors(this RouteHandlerBuilder builder) =>
        builder
            .Produces<BadRequestDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);
}
