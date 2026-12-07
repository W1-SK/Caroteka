using Caroteka.Api.Infrastructure.Configuration;

namespace Caroteka.Tests.Unit.Configuration;

public class RequestLimitsOptionsValidatorTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(RequestLimitsOptions.DefaultMaxRequestBodyBytes)]
    [InlineData(RequestLimitsOptions.UpperBoundBytes)]
    public void Accepts_limits_within_bounds(long bytes)
    {
        var result = new RequestLimitsOptionsValidator().Validate(null, new RequestLimitsOptions { MaxRequestBodyBytes = bytes });

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(RequestLimitsOptions.UpperBoundBytes + 1)]
    public void Rejects_limits_out_of_bounds(long bytes)
    {
        var result = new RequestLimitsOptionsValidator().Validate(null, new RequestLimitsOptions { MaxRequestBodyBytes = bytes });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("RequestLimits:MaxRequestBodyBytes");
    }

    [Fact]
    public void Default_is_one_megabyte() => new RequestLimitsOptions().MaxRequestBodyBytes.ShouldBe(1_048_576);
}
