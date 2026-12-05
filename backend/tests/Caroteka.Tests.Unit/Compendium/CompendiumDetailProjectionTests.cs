using System.Linq.Expressions;
using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Features.Compendium.Adventures;
using Caroteka.Api.Features.Compendium.Backgrounds;
using Caroteka.Api.Features.Compendium.Books;
using Caroteka.Api.Features.Compendium.Classes;
using Caroteka.Api.Features.Compendium.Conditions;
using Caroteka.Api.Features.Compendium.Feats;
using Caroteka.Api.Features.Compendium.Items;
using Caroteka.Api.Features.Compendium.Monsters;
using Caroteka.Api.Features.Compendium.Races;
using Caroteka.Api.Features.Compendium.Spells;
using Caroteka.Domain.Compendium;

namespace Caroteka.Tests.Unit.Compendium;

public class CompendiumDetailProjectionTests
{
    public static TheoryData<string, Func<LambdaExpression>> Projections => new()
    {
        { "spells", () => CompendiumReader.WithDetailFields(SpellDto.Projection) },
        { "monsters", () => CompendiumReader.WithDetailFields(MonsterDto.Projection) },
        { "items", () => CompendiumReader.WithDetailFields(ItemDto.Projection) },
        { "classes", () => CompendiumReader.WithDetailFields(ClassDto.Projection) },
        { "races", () => CompendiumReader.WithDetailFields(RaceDto.Projection) },
        { "backgrounds", () => CompendiumReader.WithDetailFields(BackgroundDto.Projection) },
        { "feats", () => CompendiumReader.WithDetailFields(FeatDto.Projection) },
        { "conditions", () => CompendiumReader.WithDetailFields(ConditionDto.Projection) },
        { "books", () => CompendiumReader.WithDetailFields(BookDto.Projection) },
        { "adventures", () => CompendiumReader.WithDetailFields(AdventureDto.Projection) },
    };

    [Theory]
    [MemberData(nameof(Projections))]
    public void Every_list_projection_accepts_the_detail_fields(string collection, Func<LambdaExpression> build)
    {
        var detail = build();

        var bound = ((MemberInitExpression)detail.Body).Bindings.Select(binding => binding.Member.Name).ToList();
        bound.ShouldContain(nameof(CompendiumEntryDto.Description), collection);
        bound.ShouldContain(nameof(CompendiumEntryDto.DataJson), collection);
    }

    [Fact]
    public void Projection_that_is_not_an_object_initializer_is_rejected()
    {
        var conditionDto = new ConditionDto
        {
            Id = Guid.Empty, Key = "k", Language = "en", Name = "n", Source = "s", ConditionType = "condition",
        };
        Expression<Func<Condition, ConditionDto>> constant = _ => conditionDto;

        Should.Throw<InvalidOperationException>(() => CompendiumReader.WithDetailFields(constant))
            .Message.ShouldContain("object initializer");
    }

    [Fact]
    public void Projection_that_already_binds_data_json_is_rejected()
    {
        Expression<Func<Condition, ConditionDto>> projection = condition => new ConditionDto
        {
            Id = condition.Id,
            Key = condition.Key,
            Language = condition.Language,
            Name = condition.Name,
            Source = condition.Source,
            ConditionType = condition.ConditionType,
            DataJson = condition.DataJson,
        };

        Should.Throw<InvalidOperationException>(() => CompendiumReader.WithDetailFields(projection))
            .Message.ShouldContain(nameof(CompendiumEntryDto.DataJson));
    }

    [Fact]
    public void Projection_that_already_binds_description_is_rejected()
    {
        Expression<Func<Condition, ConditionDto>> projection = condition => new ConditionDto
        {
            Id = condition.Id,
            Key = condition.Key,
            Language = condition.Language,
            Name = condition.Name,
            Source = condition.Source,
            ConditionType = condition.ConditionType,
            Description = condition.DescriptionMd,
        };

        Should.Throw<InvalidOperationException>(() => CompendiumReader.WithDetailFields(projection))
            .Message.ShouldContain(nameof(CompendiumEntryDto.Description));
    }
}
