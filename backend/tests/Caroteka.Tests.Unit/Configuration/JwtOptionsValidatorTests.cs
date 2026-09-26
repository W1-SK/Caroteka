using Caroteka.Api.Infrastructure.Configuration;

namespace Caroteka.Tests.Unit.Configuration;

public class JwtOptionsValidatorTests
{
    private readonly JwtOptionsValidator _validator = new();

    [Fact]
    public void Accepts_secret_of_32_bytes()
    {
        var result = _validator.Validate(null, Options(new string('k', 32)));

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_missing_secret(string secret)
    {
        var result = _validator.Validate(null, Options(secret));

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Jwt:Secret is not configured");
    }

    [Fact]
    public void Rejects_secret_shorter_than_32_bytes()
    {
        var result = _validator.Validate(null, Options(new string('k', 31)));

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("at least 32 bytes");
    }

    [Fact]
    public void Counts_secret_length_in_utf8_bytes()
    {
        // 16 characters, 32 bytes in UTF-8.
        var result = _validator.Validate(null, Options(new string('č', 16)));

        result.Succeeded.ShouldBeTrue();
    }

    [Fact]
    public void Rejects_missing_issuer_and_audience()
    {
        var options = Options(new string('k', 32));
        options.Issuer = "";
        options.Audience = "";

        var result = _validator.Validate(null, options);

        result.Failures.ShouldNotBeNull();
        result.Failures.ShouldContain("Jwt:Issuer is not configured.");
        result.Failures.ShouldContain("Jwt:Audience is not configured.");
    }

    private static JwtOptions Options(string secret) => new()
    {
        Secret = secret,
        Issuer = "caroteka",
        Audience = "caroteka",
    };
}
