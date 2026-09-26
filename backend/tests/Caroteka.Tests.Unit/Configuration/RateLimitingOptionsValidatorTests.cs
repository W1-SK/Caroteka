using Caroteka.Api.Infrastructure.Configuration;

namespace Caroteka.Tests.Unit.Configuration;

public class RateLimitingOptionsValidatorTests
{
    [Fact]
    public void Rejects_non_positive_rate_limits()
    {
        var options = new RateLimitingOptions
        {
            Global = new FixedWindowLimit { PermitLimit = 100, WindowSeconds = 60 },
            Auth = new FixedWindowLimit { PermitLimit = 0, WindowSeconds = 60 },
            Join = new FixedWindowLimit { PermitLimit = 5, WindowSeconds = 0 },
        };

        var result = new RateLimitingOptionsValidator().Validate(null, options);

        result.Failures.ShouldNotBeNull();
        result.Failures.ShouldBe(
        [
            "RateLimiting:Auth:PermitLimit must be greater than zero.",
            "RateLimiting:Join:WindowSeconds must be greater than zero.",
        ]);
    }
}
