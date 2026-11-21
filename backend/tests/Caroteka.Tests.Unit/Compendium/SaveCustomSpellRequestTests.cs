using System.Reflection;
using Caroteka.Api.Features.Homebrew;
using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Domain.Compendium;

namespace Caroteka.Tests.Unit.Compendium;

public class SaveCustomSpellRequestTests
{
    [Fact]
    public void Documented_schools_match_the_domain_list()
    {
        var documented = typeof(SaveCustomSpellRequest).GetProperty(nameof(SaveCustomSpellRequest.School))!
            .GetCustomAttribute<DocumentedValuesAttribute>()!;

        documented.Values.ShouldBe(SpellSchools.All);
    }

    [Theory]
    [InlineData("necromancy", true)]
    [InlineData("Psionic", false)]
    public void Validator_accepts_only_the_eight_schools(string school, bool valid)
    {
        var request = new SaveCustomSpellRequest
        {
            Name = "Kouzlo",
            Level = 1,
            School = school,
            CastingTime = "1 akce",
            Range = "Sebe",
            Components = "V",
            Duration = "Okamžité",
        };

        new SaveCustomSpellRequestValidator().Validate(request).IsValid.ShouldBe(valid);
    }
}
