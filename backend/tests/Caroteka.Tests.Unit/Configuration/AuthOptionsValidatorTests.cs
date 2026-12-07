using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Caroteka.Tests.Unit.Configuration;

public class AuthOptionsValidatorTests
{
    private readonly AuthOptionsValidator _productionValidator = new(new TestHostEnvironment(Environments.Production));
    private readonly AuthOptionsValidator _testingValidator = new(new TestHostEnvironment(HostEnvironmentExtensions.Testing));

    [Fact]
    public void Defaults_are_valid_in_production()
    {
        var result = _productionValidator.Validate(null, new AuthOptions());

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(PasswordHashingOptions.MaximumQueueTimeoutSeconds + 1)]
    public void Password_hashing_queue_timeout_out_of_range_fails(int seconds)
    {
        var options = new AuthOptions { PasswordHashing = new PasswordHashingOptions { QueueTimeoutSeconds = seconds } };

        var result = _productionValidator.Validate(null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage!.ShouldContain("Auth:PasswordHashing:QueueTimeoutSeconds");
    }

    [Fact]
    public void Password_hashing_queue_timeout_defaults_to_ten_seconds() =>
        new PasswordHashingOptions().QueueTimeoutSeconds.ShouldBe(10);

    [Fact]
    public void Access_tokens_are_short_lived_by_default() =>
        new AuthOptions().AccessTokenMinutes.ShouldBe(15);

    [Fact]
    public void FamilyMaxDays_below_RefreshTokenDays_fails()
    {
        var options = new AuthOptions { RefreshTokenDays = 10, FamilyMaxDays = 7 };

        var result = _productionValidator.Validate(null, options);

        result.Failed.ShouldBeTrue();
    }

    [Fact]
    public void Unspecified_samesite_fails()
    {
        var options = new AuthOptions
        {
            RefreshCookie = new RefreshCookieOptions { SameSite = SameSiteMode.Unspecified },
        };

        var result = _productionValidator.Validate(null, options);

        result.Failed.ShouldBeTrue();
    }

    [Fact]
    public void Weak_argon2_parameters_fail_in_production_but_are_allowed_in_testing()
    {
        var options = new AuthOptions
        {
            PasswordHashing = new PasswordHashingOptions { MemoryKiB = 1024, Iterations = 1, Parallelism = 1 },
        };

        _productionValidator.Validate(null, options).Failed.ShouldBeTrue();
        _testingValidator.Validate(null, options).Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Argon2_memory_below_8x_parallelism_fails_in_all_environments()
    {
        var options = new AuthOptions
        {
            PasswordHashing = new PasswordHashingOptions { MemoryKiB = 12, Iterations = 2, Parallelism = 2 },
        };

        _testingValidator.Validate(null, options).Failed.ShouldBeTrue();
    }
}
