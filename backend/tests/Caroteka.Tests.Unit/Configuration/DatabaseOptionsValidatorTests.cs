using Caroteka.Api.Infrastructure.Configuration;

namespace Caroteka.Tests.Unit.Configuration;

public class DatabaseOptionsValidatorTests
{
    private readonly DatabaseOptionsValidator _validator = new();

    [Fact]
    public void Accepts_valid_connection_string()
    {
        var result = _validator.Validate(null, new DatabaseOptions { Default = "Host=db;Database=caroteka;Username=app;Password=pw" });

        result.Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Rejects_missing_connection_string(string value)
    {
        var result = _validator.Validate(null, new DatabaseOptions { Default = value });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("ConnectionStrings:Default is not configured");
    }

    [Fact]
    public void Rejects_connection_string_without_host()
    {
        var result = _validator.Validate(null, new DatabaseOptions { Default = "Database=caroteka;Username=app" });

        result.Failed.ShouldBeTrue();
    }

    [Fact]
    public void Does_not_leak_password_of_malformed_connection_string()
    {
        var result = _validator.Validate(null, new DatabaseOptions { Default = "Host=db;Password=hunter2;Bogus Key=1" });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotContain("hunter2");
    }
}
