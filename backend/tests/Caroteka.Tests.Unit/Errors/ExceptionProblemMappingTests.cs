using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Domain;
using Microsoft.AspNetCore.Http;

namespace Caroteka.Tests.Unit.Errors;

public class ExceptionProblemMappingTests
{
    public static TheoryData<Exception, int, bool> Cases => new()
    {
        { new DomainException("Rule broken."), 422, true },
        { new NotFoundException("Character was not found."), 404, true },
        { new ForbiddenException("Not your campaign."), 403, true },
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
}
