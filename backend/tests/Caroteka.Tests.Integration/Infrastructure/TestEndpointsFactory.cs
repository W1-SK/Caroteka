using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Infrastructure;

public class TestEndpointsFactory : CarotekaApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(TestEndpointsController).Assembly);
        });
    }
}

// MVC actions must be instance methods.
#pragma warning disable CA1822
[ApiController]
[Route("api/v1/test")]
public sealed class TestEndpointsController : ControllerBase
{
    public const string SecretDetail = "Npgsql password=hunter2 leaked";

    [HttpGet("domain-error")]
    public IActionResult DomainError() => throw new DomainException("Character level cannot exceed 20.");

    [HttpGet("not-found")]
    public IActionResult Missing() => throw NotFoundException.For("Character");

    [HttpGet("forbidden")]
    public IActionResult Forbidden() => throw new ForbiddenException("Only the campaign's DM can do this.");

    [HttpGet("crash")]
    public IActionResult Crash() => throw new InvalidOperationException(SecretDetail);
}
#pragma warning restore CA1822
