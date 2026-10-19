using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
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
            services.AddScoped<IValidator<TestRequest>, TestRequestValidator>();
        });
    }
}

public sealed record TestRequest(string? Name, int Level);

public sealed class TestSearchQuery : PageQuery
{
    public string? Text { get; set; }
}

public sealed class TestRequestValidator : AbstractValidator<TestRequest>
{
    public TestRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty();
        RuleFor(request => request.Level).InclusiveBetween(1, 20);
    }
}

// MVC actions must be instance methods.
#pragma warning disable CA1822
[ApiController]
[Route("api/v1/test")]
public sealed class TestEndpointsController : ControllerBase
{
    public const string SecretDetail = "Npgsql password=hunter2 leaked";

    [HttpGet("protected")]
    public IActionResult Protected() => Ok(new { User = User.Identity?.Name });

    [HttpGet("admin-only")]
    [Authorize(Roles = "Admin")]
    public IActionResult AdminOnly() => Ok(new { ok = true });

    [AllowAnonymous]
    [HttpGet("domain-error")]
    public IActionResult DomainError() => throw new DomainException("Character level cannot exceed 20.");

    [AllowAnonymous]
    [HttpGet("not-found")]
    public IActionResult Missing() => throw NotFoundException.For("Character");

    [AllowAnonymous]
    [HttpGet("forbidden")]
    public IActionResult Forbidden() => throw new ForbiddenException("Only the campaign's DM can do this.");

    [AllowAnonymous]
    [HttpGet("crash")]
    public IActionResult Crash() => throw new InvalidOperationException(SecretDetail);

    [AllowAnonymous]
    [HttpPost("validated")]
    public IActionResult Validated(TestRequest request) => Ok(request);

    [AllowAnonymous]
    [HttpGet("paged")]
    public PagedResult<int> Paged([FromQuery] PageQuery query) =>
        PagedResult.Create(Enumerable.Range(query.Skip, query.ResolvedPageSize).ToList(), query, 1000);

    [AllowAnonymous]
    [HttpGet("search")]
    public PagedResult<int> Search([FromQuery] TestSearchQuery query) =>
        PagedResult.Create(Enumerable.Range(query.Skip, query.ResolvedPageSize).ToList(), query, 1000);
}
#pragma warning restore CA1822
