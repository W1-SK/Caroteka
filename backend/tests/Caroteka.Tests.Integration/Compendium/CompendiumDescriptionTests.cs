using System.Linq.Expressions;
using System.Text.Json;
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
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Compendium;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Compendium;

public class CompendiumDescriptionTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Fact]
    public async Task Detail_returns_markdown_description_with_record_links()
    {
        var fireball = CompendiumId.Create(CompendiumCategory.Spell, "fireball|phb", CompendiumLanguage.English);
        var acidArrow = CompendiumId.Create(CompendiumCategory.Spell, "acid-arrow|phb", CompendiumLanguage.English);
        var goblin = CompendiumId.Create(CompendiumCategory.Monster, "goblin|mm", CompendiumLanguage.English);

        var spell = await GetJsonAsync($"/api/v1/spells/{fireball}");
        var monster = await GetJsonAsync($"/api/v1/monsters/{goblin}");

        spell.GetProperty("description").GetString().ShouldBe(
            $"Test text about a burst.\n\nUnlike [Acid Arrow](/spells/{acidArrow}) or detect testing, it scares [goblins](/monsters/{goblin}).");
        monster.GetProperty("description").GetString()!.ShouldStartWith("## Special Traits\n\n***Nimble Escape.***");
    }

    [Theory]
    [InlineData("spells")]
    [InlineData("monsters")]
    [InlineData("items")]
    [InlineData("classes")]
    [InlineData("races")]
    [InlineData("backgrounds")]
    [InlineData("feats")]
    [InlineData("conditions")]
    [InlineData("books")]
    [InlineData("adventures")]
    public async Task List_items_never_carry_a_description(string collection)
    {
        var page = await GetJsonAsync($"/api/v1/{collection}?language=en&pageSize=100");

        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.ShouldNotBeEmpty();
        items.ShouldAllBe(item => item.GetProperty("description").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task Only_the_detail_projection_reads_the_description_and_data_json_columns()
    {
        await using var factory = Database.CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        (string List, string Detail)[] queries =
        [
            Sql(db, SpellDto.Projection), Sql(db, MonsterDto.Projection), Sql(db, ItemDto.Projection), Sql(db, ClassDto.Projection),
            Sql(db, RaceDto.Projection), Sql(db, BackgroundDto.Projection), Sql(db, FeatDto.Projection),
            Sql(db, ConditionDto.Projection), Sql(db, BookDto.Projection), Sql(db, AdventureDto.Projection),
        ];

        queries.ShouldAllBe(sql => !sql.List.Contains("description_md") && !sql.List.Contains("data_json"));
        queries.ShouldAllBe(sql => sql.Detail.Contains("description_md") && sql.Detail.Contains("data_json"));
    }

    private static (string List, string Detail) Sql<TEntry, TDto>(ApplicationDbContext db, Expression<Func<TEntry, TDto>> projection)
        where TEntry : CompendiumEntry
        where TDto : CompendiumEntryDto =>
        (db.Set<TEntry>().Select(projection).ToQueryString(),
            db.Set<TEntry>().Select(CompendiumReader.WithDetailFields(projection)).ToQueryString());
}
