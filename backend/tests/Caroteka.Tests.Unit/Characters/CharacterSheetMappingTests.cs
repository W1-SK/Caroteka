using System.Text.Json;
using Caroteka.Api.Features.Characters;
using Caroteka.Domain.Characters;

namespace Caroteka.Tests.Unit.Characters;

public class CharacterSheetMappingTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Resources_round_trip_with_optional_max_and_reset()
    {
        var dto = new CharacterSheetDataDto
        {
            Resources = new Dictionary<string, CharacterResourceDto>
            {
                ["SecondWind"] = new() { Current = 1, Max = 1, ResetOn = ResourceRecovery.ShortRest },
                ["Rage"] = new() { Current = 2, Max = 3, ResetOn = ResourceRecovery.LongRest },
                ["Arrows"] = new() { Current = 17 },
            },
        };

        var domain = CharacterMapping.ToSheetDomain(dto);

        var arrows = domain.Resources.Single(r => r.Name == "Arrows");
        arrows.CurrentUses.ShouldBe(17);
        arrows.MaxUses.ShouldBeNull();
        arrows.RecoveryType.ShouldBeNull();

        var back = ToDetail(domain).SheetData.Resources;
        back.Count.ShouldBe(3);
        back["SecondWind"].ShouldBe(new CharacterResourceDto { Current = 1, Max = 1, ResetOn = "ShortRest" });
        back["Rage"].ShouldBe(new CharacterResourceDto { Current = 2, Max = 3, ResetOn = "LongRest" });
        back["Arrows"].ShouldBe(new CharacterResourceDto { Current = 17 });
    }

    [Fact]
    public void New_sheet_fields_round_trip_and_map_onto_personality()
    {
        var dto = new CharacterSheetDataDto
        {
            Inspiration = true,
            Proficiencies = new CharacterProficienciesDto { Armor = ["Shields"], Weapons = ["Martial weapons"], Tools = ["Smith's tools"] },
            Resistances = ["poison"],
            Immunities = ["disease"],
            Senses = ["Darkvision 60 ft"],
            Attacks =
            [
                new CharacterAttackDto { Name = "Battleaxe", AttackBonus = 5, Damage = "1d8+3", DamageType = "slashing", Range = "5 ft", Notes = "Versatile 1d10+3" },
            ],
            Appearance = "Red braided beard.",
            Backstory = "Lost his clan hold to a dragon.",
            Notes = "Owes 20 gp.",
        };

        var domain = CharacterMapping.ToSheetDomain(dto);
        domain.Personality.Appearance.ShouldBe("Red braided beard.");
        domain.Personality.Backstory.ShouldBe("Lost his clan hold to a dragon.");

        var back = ToDetail(domain).SheetData;
        back.Inspiration.ShouldBeTrue();
        back.Proficiencies.Armor.ShouldBe(["Shields"]);
        back.Proficiencies.Weapons.ShouldBe(["Martial weapons"]);
        back.Proficiencies.Tools.ShouldBe(["Smith's tools"]);
        back.Resistances.ShouldBe(["poison"]);
        back.Immunities.ShouldBe(["disease"]);
        back.Senses.ShouldBe(["Darkvision 60 ft"]);
        back.Attacks.Single().ShouldBe(dto.Attacks[0]);
        back.Appearance.ShouldBe(dto.Appearance);
        back.Backstory.ShouldBe(dto.Backstory);
        back.Notes.ShouldBe(dto.Notes);
    }

    [Fact]
    public void Stored_sheet_without_new_fields_deserializes_with_defaults()
    {
        const string storedJson = """
            {
              "skills": [],
              "savingThrows": [{ "abilityName": "Strength", "isProficient": true, "miscModifier": 0 }],
              "languages": ["Common"],
              "featuresAndTraits": [],
              "conditions": [],
              "resources": [{ "name": "Rage", "currentUses": 2, "maxUses": 2, "recoveryType": "LongRest" }],
              "passivePerception": 10,
              "personality": { "appearance": "", "personalityTraits": "Brave", "ideals": "", "bonds": "", "flaws": "", "backstory": "" }
            }
            """;

        var domain = JsonSerializer.Deserialize<CharacterSheetData>(storedJson, Web)!;
        var sheet = ToDetail(domain).SheetData;

        sheet.Resources["Rage"].ShouldBe(new CharacterResourceDto { Current = 2, Max = 2, ResetOn = "LongRest" });
        sheet.PersonalityTraits.ShouldBe("Brave");
        sheet.Inspiration.ShouldBeFalse();
        sheet.Proficiencies.Armor.ShouldBeEmpty();
        sheet.Resistances.ShouldBeEmpty();
        sheet.Attacks.ShouldBeEmpty();
        sheet.Notes.ShouldBe(string.Empty);
    }

    [Fact]
    public void Duplicate_resource_names_in_stored_data_do_not_break_reads()
    {
        var domain = new CharacterSheetData
        {
            Resources =
            [
                new ResourceEntry { Name = "Ki", CurrentUses = 1, MaxUses = 2 },
                new ResourceEntry { Name = "Ki", CurrentUses = 2, MaxUses = 2 },
            ],
        };

        ToDetail(domain).SheetData.Resources["Ki"].Current.ShouldBe(2);
    }

    [Fact]
    public void Validator_rejects_invalid_resources_per_key()
    {
        var dto = new CharacterSheetDataDto
        {
            Resources = new Dictionary<string, CharacterResourceDto>
            {
                ["Negative"] = new() { Current = -1 },
                ["Overfull"] = new() { Current = 3, Max = 2 },
                ["Daily"] = new() { Current = 1, ResetOn = "Dawn" },
                ["Valid"] = new() { Current = 0, Max = 4, ResetOn = "ShortRest" },
            },
        };

        var errors = new CharacterSheetDataDtoValidator().Validate(dto).Errors.Select(e => e.PropertyName).ToList();

        errors.ShouldBe(
            ["Resources[Negative].Current", "Resources[Overfull].Max", "Resources[Daily].ResetOn"],
            ignoreOrder: true);
    }

    [Fact]
    public void Validator_rejects_null_collections_and_oversized_values()
    {
        var dto = new CharacterSheetDataDto
        {
            Resistances = null!,
            Proficiencies = new CharacterProficienciesDto { Tools = null! },
            Attacks = [null!, new CharacterAttackDto { Name = "", Damage = "1d6" }],
            Senses = [.. Enumerable.Repeat("Blindsight", 51)],
            Notes = new string('x', 10_001),
        };

        var errors = new CharacterSheetDataDtoValidator().Validate(dto).Errors.Select(e => e.PropertyName).ToHashSet();

        errors.ShouldContain("Resistances");
        errors.ShouldContain("Proficiencies.Tools");
        errors.ShouldContain("Attacks[0]");
        errors.ShouldContain("Attacks[1].Name");
        errors.ShouldContain("Senses");
        errors.ShouldContain("Notes");
    }

    private static CharacterDetailDto ToDetail(CharacterSheetData sheet)
    {
        var character = Character.Create(
            Guid.CreateVersion7(), "Mapper", "Fighter", "Dwarf", null, null, new AbilityScores(), 10, DateTimeOffset.UnixEpoch);
        character.ReplaceSheetData(sheet, DateTimeOffset.UnixEpoch);
        return CharacterMapping.ToDetailDto(character);
    }
}
