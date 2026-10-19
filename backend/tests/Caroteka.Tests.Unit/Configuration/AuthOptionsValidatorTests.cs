using Caroteka.Api.Features.Identity;
using Microsoft.AspNetCore.Http;

namespace Caroteka.Tests.Unit.Configuration;

public class AuthOptionsValidatorTests
{
    private readonly AuthOptionsValidator _validator = new();

    [Fact]
    public void Defaults_are_valid()
    {
        var result = _validator.Validate(null, new AuthOptions());

        result.Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void FamilyMaxDays_below_RefreshTokenDays_fails()
    {
        var options = new AuthOptions { RefreshTokenDays = 10, FamilyMaxDays = 7 };

        var result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
    }

    [Fact]
    public void Unspecified_samesite_fails()
    {
        var options = new AuthOptions
        {
            RefreshCookie = new RefreshCookieOptions { SameSite = SameSiteMode.Unspecified },
        };

        var result = _validator.Validate(null, options);

        result.Failed.ShouldBeTrue();
    }
}
