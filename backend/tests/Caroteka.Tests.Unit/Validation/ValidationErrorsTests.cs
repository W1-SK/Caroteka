using Caroteka.Api.Infrastructure.Validation;
using FluentValidation.Results;

namespace Caroteka.Tests.Unit.Validation;

public class ValidationErrorsTests
{
    [Theory]
    [InlineData("PageSize", "pageSize")]
    [InlineData("Items[0].Name", "items[0].name")]
    [InlineData("Inventory.Coins.Gold", "inventory.coins.gold")]
    [InlineData("", "")]
    public void Converts_property_names_to_json_paths(string propertyName, string expected)
    {
        ValidationErrors.ToJsonPath(propertyName).ShouldBe(expected);
    }

    [Fact]
    public void Groups_failures_by_property()
    {
        var errors = ValidationErrors.ToDictionary(
        [
            new ValidationFailure("Name", "Too short."),
            new ValidationFailure("Name", "Invalid characters."),
            new ValidationFailure("Level", "Out of range."),
        ]);

        errors["name"].ShouldBe(["Too short.", "Invalid characters."]);
        errors["level"].ShouldBe(["Out of range."]);
    }
}
