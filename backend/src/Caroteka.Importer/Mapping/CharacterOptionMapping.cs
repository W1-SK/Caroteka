using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Mapping;

internal static class CharacterOptionMapping
{
    public const string NoHitDie = "no hit die (sidekick class)";

    // 2014 class records do not carry "primaryAbility"; these are the primary abilities listed in the
    // class overview table of the 2014 rules.
    private static readonly Dictionary<string, string> PrimaryAbilities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Artificer"] = "Intelligence", ["Barbarian"] = "Strength", ["Bard"] = "Charisma", ["Cleric"] = "Wisdom",
        ["Druid"] = "Wisdom", ["Fighter"] = "Strength or Dexterity", ["Monk"] = "Dexterity and Wisdom",
        ["Mystic"] = "Intelligence", ["Paladin"] = "Strength and Charisma", ["Ranger"] = "Dexterity and Wisdom",
        ["Rogue"] = "Dexterity", ["Sorcerer"] = "Charisma", ["Warlock"] = "Charisma", ["Wizard"] = "Intelligence",
    };

    private static readonly Dictionary<string, string> FeatCategories = new(StringComparer.Ordinal)
    {
        ["G"] = "General", ["O"] = "Origin", ["FS"] = "Fighting Style", ["EB"] = "Epic Boon", ["D"] = "Dragonmark",
    };

    public static MapOutcome Class(JsonObject data, CompendiumEntryHeader header)
    {
        var context = $"class '{data["name"]}|{header.Source}'";
        if (data["hd"] is not JsonObject hitDie || Int(hitDie["faces"]) is not { } faces)
        {
            return MapOutcome.Skip(NoHitDie);
        }

        var name = String(data["name"])!;
        var primary = data["primaryAbility"] is JsonArray options
            ? JoinOr(options.OfType<JsonObject>().Select(option => string.Join(" and ", option.Select(pair => Abilities[pair.Key]))))
            : PrimaryAbilities.TryGetValue(name, out var known) ? known
            : throw new ImportException($"{context}: no primary ability known.");
        var saves = Strings(data["proficiency"]).Select(code =>
            Abilities.TryGetValue(code, out var ability) ? ability : throw new ImportException($"{context}: unknown ability '{code}'.")).ToList();
        var spellcasting = String(data["spellcastingAbility"]);

        return MapOutcome.Of(new ClassRow(
            header,
            $"d{faces}",
            primary,
            saves.Select(save => save.ToLowerInvariant()).ToList(),
            saves.Count == 0 ? "None" : string.Join(", ", saves),
            spellcasting is null ? null : Abilities.GetValueOrDefault(spellcasting, spellcasting)));
    }

    public static MapOutcome Race(JsonObject data, CompendiumEntryHeader header)
    {
        var sizes = Strings(data["size"]).ToList();
        var sizeNames = sizes.Select(code => code switch
        {
            "T" => "Tiny", "S" => "Small", "M" => "Medium", "L" => "Large", "H" => "Huge", "G" => "Gargantuan",
            "V" => "Varies",
            _ => throw new ImportException($"race '{data["name"]}|{header.Source}': unknown size '{code}'."),
        }).ToList();

        if (sizeNames.Count == 0)
        {
            sizeNames.Add("Medium");
        }

        var speed = data["speed"] switch
        {
            JsonObject obj => Int(obj["walk"]) ?? Int((obj["walk"] as JsonObject)?["number"]),
            var node => Int(node),
        };

        return MapOutcome.Of(new RaceRow(
            header,
            JoinOr(sizeNames),
            sizeNames[0].ToLowerInvariant(),
            speed is null ? "—" : $"{speed} ft.",
            AbilityBonuses(data["ability"] as JsonArray)));
    }

    public static MapOutcome Background(JsonObject data, CompendiumEntryHeader header) => MapOutcome.Of(new BackgroundRow(
        header,
        Proficiencies(data["skillProficiencies"] as JsonArray),
        Proficiencies(data["toolProficiencies"] as JsonArray),
        Proficiencies(data["languageProficiencies"] as JsonArray)));

    public static MapOutcome Feat(JsonObject data, CompendiumEntryHeader header)
    {
        var category = String(data["category"]);
        return MapOutcome.Of(new FeatRow(
            header,
            category is null ? null : FeatCategories.GetValueOrDefault(category, category),
            Prerequisite(data["prerequisite"] as JsonArray)));
    }

    private static string? AbilityBonuses(JsonArray? abilities)
    {
        var first = abilities?.OfType<JsonObject>().FirstOrDefault();
        if (first is null)
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var (key, value) in first)
        {
            if (Abilities.ContainsKey(key) && Int(value) is { } bonus)
            {
                parts.Add($"{Capitalize(key)} {(bonus >= 0 ? "+" : string.Empty)}{bonus}");
            }
            else if (key == "choose" && value is JsonObject choose)
            {
                var from = Strings(choose["from"]).Select(Capitalize).ToList();
                var count = Int(choose["count"]) ?? 1;
                var amount = Int(choose["amount"]) ?? 1;
                parts.Add(from.Count == 0
                    ? $"Choose {count} (+{amount})"
                    : $"Choose {count} of {string.Join(", ", from)} (+{amount})");
            }
        }

        return JoinNonEmpty(", ", parts);
    }

    private static string? Proficiencies(JsonArray? options)
    {
        var first = options?.OfType<JsonObject>().FirstOrDefault();
        if (first is null)
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var (key, value) in first)
        {
            switch (key)
            {
                case "choose" when value is JsonObject choose:
                    var from = Strings(choose["from"]).Select(item => Title(WithoutSource(item))).ToList();
                    parts.Add($"Choose {Int(choose["count"]) ?? 1} of {string.Join(", ", from)}");
                    break;
                case "any" or "anyStandard" or "anyExotic" or "anyArtisansTool" or "anyMusicalInstrument" or "anyGamingSet"
                    or "anyTool" or "anySkill" or "anyLanguage":
                    parts.Add($"{Title(SplitCamel(key))} ({Int(value) ?? 1})");
                    break;
                default:
                    if (value is JsonValue flag && flag.TryGetValue<bool>(out var enabled) && enabled)
                    {
                        parts.Add(Title(WithoutSource(key)));
                    }

                    break;
            }
        }

        return JoinNonEmpty(", ", parts);
    }

    private static string? Prerequisite(JsonArray? prerequisites)
    {
        if (prerequisites is null)
        {
            return null;
        }

        var alternatives = prerequisites.OfType<JsonObject>().Select(prerequisite =>
        {
            var parts = new List<string>();
            foreach (var (key, value) in prerequisite)
            {
                switch (key)
                {
                    case "level":
                        var level = value is JsonObject levelObject ? Int(levelObject["level"]) : Int(value);
                        var className = String((value as JsonObject)?["class"]?["name"]);
                        parts.Add(className is null ? $"Level {level}" : $"Level {level} {className}");
                        break;
                    case "ability":
                        parts.Add(JoinOr((value as JsonArray ?? []).OfType<JsonObject>().SelectMany(ability =>
                            ability.Select(pair => $"{Abilities.GetValueOrDefault(pair.Key, pair.Key)} {Int(pair.Value)}"))));
                        break;
                    case "race":
                        parts.Add(JoinOr((value as JsonArray ?? []).OfType<JsonObject>().Select(race =>
                        {
                            var raceName = Title(String(race["name"]) ?? "?");
                            return String(race["subrace"]) is { } subrace ? $"{raceName} ({Title(subrace)})" : raceName;
                        })));
                        break;
                    case "spellcasting" or "spellcasting2020" or "spellcastingFeature" or "spellcastingPrepared":
                        parts.Add("The ability to cast at least one spell");
                        break;
                    case "proficiency":
                        parts.AddRange((value as JsonArray ?? []).OfType<JsonObject>().SelectMany(proficiency =>
                            proficiency.Select(pair => $"Proficiency with {String(pair.Value)} {pair.Key}")));
                        break;
                    case "other" or "otherSummary":
                        if (String(value) is { } other)
                        {
                            parts.Add(Plain(other));
                        }
                        else if (value is JsonObject summary && String(summary["entry"]) is { } entry)
                        {
                            parts.Add(Plain(entry));
                        }

                        break;
                    case "note":
                        break;
                    default:
                        var names = value is JsonArray list
                            ? list.Select(item => item is JsonObject named ? String(named["name"]) : String(item)).OfType<string>()
                            : [];
                        var rendered = JoinOr(names.Select(name => Title(WithoutSource(name))));
                        parts.Add(rendered.Length > 0 ? $"{Title(SplitCamel(key))}: {rendered}" : Title(SplitCamel(key)));
                        break;
                }
            }

            return string.Join(", ", parts.Where(part => part.Length > 0));
        }).Where(text => text.Length > 0).ToList();

        return alternatives.Count == 0 ? null : string.Join("; or ", alternatives);
    }

    private static string SplitCamel(string key) =>
        string.Concat(key.Select((character, index) => index > 0 && char.IsUpper(character) ? " " + char.ToLowerInvariant(character) : character.ToString()));
}
