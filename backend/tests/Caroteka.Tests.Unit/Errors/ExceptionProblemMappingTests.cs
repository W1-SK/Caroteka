using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Domain;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;

namespace Caroteka.Tests.Unit.Errors;

public class ExceptionProblemMappingTests
{
    public static TheoryData<Exception, int, bool> Cases => new()
    {
        { new ValidationException([new ValidationFailure("Name", "Required")]), 422, false },
        { new DomainException("Rule broken."), 422, true },
        { new UnauthorizedException("Invalid credentials."), 401, true },
        { new ConflictException("Email already taken."), 409, true },
        { new NotFoundException("Character was not found."), 404, true },
        { new ForbiddenException("Not your campaign."), 403, true },
        { new ServiceUnavailableException("Busy.", TimeSpan.FromSeconds(5)), 503, true },
        { new BadHttpRequestException("Body too large.", StatusCodes.Status413PayloadTooLarge), 413, false },
        { new InvalidOperationException("Connection string leaked here."), 500, false },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Maps_exception_to_status(Exception exception, int expectedStatus, bool exposesMessage)
    {
        var mapping = ExceptionProblemMapping.For(exception);

        mapping.Status.ShouldBe(expectedStatus);
        mapping.ExposeMessage.ShouldBe(exposesMessage);
    }

    [Fact]
    public void Conflict_title_covers_overlapping_writes_and_duplicates() =>
        ExceptionProblemMapping.For(new ConflictException("Changed by another request."))
            .Title.ShouldBe("The request conflicts with the current state of the resource.");
}
