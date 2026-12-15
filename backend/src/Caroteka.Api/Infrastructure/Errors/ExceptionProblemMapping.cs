using Caroteka.Domain;
using FluentValidation;

namespace Caroteka.Api.Infrastructure.Errors;

public sealed record ExceptionProblem(int Status, string Title, bool ExposeMessage);

public static class ExceptionProblemMapping
{
    public static ExceptionProblem For(Exception exception) => exception switch
    {
        ValidationException => new(StatusCodes.Status422UnprocessableEntity, "One or more validation errors occurred.", false),
        DomainException => new(StatusCodes.Status422UnprocessableEntity, "The request violates a business rule.", true),
        UnauthorizedException => new(StatusCodes.Status401Unauthorized, "Authentication failed.", true),
        ConflictException => new(StatusCodes.Status409Conflict, "The request conflicts with the current state of the resource.", true),
        NotFoundException => new(StatusCodes.Status404NotFound, "The resource was not found.", true),
        ForbiddenException => new(StatusCodes.Status403Forbidden, "Access to the resource is forbidden.", true),
        ServiceUnavailableException => new(StatusCodes.Status503ServiceUnavailable, "The service is temporarily overloaded.", true),
        BadHttpRequestException badRequest => new(badRequest.StatusCode, "The request could not be processed.", false),
        _ => new(StatusCodes.Status500InternalServerError, "An unexpected error occurred.", false),
    };
}
