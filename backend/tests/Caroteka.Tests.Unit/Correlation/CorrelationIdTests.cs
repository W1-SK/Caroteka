using Caroteka.Api.Infrastructure.Correlation;

namespace Caroteka.Tests.Unit.Correlation;

public class CorrelationIdTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e")]
    [InlineData("frontend.request_42")]
    public void Accepts_safe_identifiers(string value)
    {
        CorrelationId.IsAcceptable(value).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("line\nbreak")]
    [InlineData("<script>")]
    [InlineData("ünïcode")]
    public void Rejects_unsafe_identifiers(string? value)
    {
        CorrelationId.IsAcceptable(value).ShouldBeFalse();
    }

    [Fact]
    public void Rejects_identifiers_longer_than_64_characters()
    {
        CorrelationId.IsAcceptable(new string('a', 64)).ShouldBeTrue();
        CorrelationId.IsAcceptable(new string('a', 65)).ShouldBeFalse();
    }

    [Fact]
    public void Generated_identifiers_are_acceptable()
    {
        CorrelationId.IsAcceptable(CorrelationId.New()).ShouldBeTrue();
    }
}
