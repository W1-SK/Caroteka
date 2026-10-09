using System.Globalization;
using System.Text.Json.Nodes;
using Caroteka.Domain.Compendium;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Mapping;

internal static class ItemMapping
{
    private static readonly Dictionary<string, string> Types = new(StringComparer.Ordinal)
    {
        ["A"] = "Ammunition", ["AF"] = "Ammunition (Futuristic)", ["AT"] = "Artisan's Tools", ["EM"] = "Eldritch Machine",
        ["EXP"] = "Explosive", ["FD"] = "Food and Drink", ["G"] = "Adventuring Gear", ["GS"] = "Gaming Set",
        ["GV"] = "Generic Variant", ["HA"] = "Heavy Armor", ["IDG"] = "Illegal Drug", ["INS"] = "Instrument",
        ["LA"] = "Light Armor", ["M"] = "Melee Weapon", ["MA"] = "Medium Armor", ["MNT"] = "Mount",
        ["MR"] = "Master Rune", ["OTH"] = "Other", ["P"] = "Potion", ["R"] = "Ranged Weapon", ["RD"] = "Rod",
        ["RG"] = "Ring", ["S"] = "Shield", ["SC"] = "Scroll", ["SCF"] = "Spellcasting Focus",
        ["SHP"] = "Vehicle (Water)", ["SPC"] = "Vehicle (Space)", ["AIR"] = "Vehicle (Air)", ["VEH"] = "Vehicle (Land)",
        ["T"] = "Tools", ["TAH"] = "Tack and Harness", ["TB"] = "Trade Bar", ["TG"] = "Trade Good", ["WD"] = "Wand",
        ["$"] = "Treasure", ["$A"] = "Treasure (Art Object)", ["$C"] = "Treasure (Coinage)", ["$G"] = "Treasure (Gemstone)",
    };

    private static readonly Dictionary<string, string> DamageTypes = new(StringComparer.Ordinal)
    {
        ["A"] = "acid", ["B"] = "bludgeoning", ["C"] = "cold", ["F"] = "fire", ["O"] = "force", ["L"] = "lightning",
        ["N"] = "necrotic", ["P"] = "piercing", ["I"] = "poison", ["Y"] = "psychic", ["R"] = "radiant",
        ["S"] = "slashing", ["T"] = "thunder",
    };

    private static readonly Dictionary<string, string> Properties = new(StringComparer.Ordinal)
    {
        ["A"] = "ammunition", ["AF"] = "ammunition (futuristic)", ["BF"] = "burst fire", ["ER"] = "extended reach",
        ["F"] = "finesse", ["H"] = "heavy", ["L"] = "light", ["LD"] = "loading", ["R"] = "reach", ["RLD"] = "reload",
        ["S"] = "special", ["T"] = "thrown", ["2H"] = "two-handed", ["V"] = "versatile",
        ["Vst"] = "vestige of divergence", ["Evo"] = "evolving item",
    };

    public static MapOutcome Map(JsonObject data, CompendiumEntryHeader header)
    {
        var context = $"item '{data["name"]}|{header.Source}'";
        var itemType = ItemType(data, context);
        var rarity = String(data["rarity"]) ?? "none";
        var rarityDisplay = Title(rarity);
        var (requiresAttunement, requirement) = data["reqAttune"] switch
        {
            JsonValue value when value.TryGetValue<bool>(out var flag) => (flag, null),
            JsonValue value when value.TryGetValue<string>(out var text) => (true, (string?)Plain(text)),
            _ => (false, null),
        };

        var propertyNames = (data["property"] as JsonArray ?? []).Select(node => node switch
        {
            JsonObject obj => String(obj["uid"]),
            _ => String(node),
        }).OfType<string>().Select(code =>
        {
            var bare = WithoutSource(code);
            return Properties.TryGetValue(bare, out var name) ? name : throw new ImportException($"{context}: unknown property '{code}'.");
        }).ToList();

        return MapOutcome.Of(new ItemRow(
            header,
            itemType,
            Token(itemType),
            rarityDisplay,
            Token(rarity),
            requiresAttunement,
            requirement,
            Decimal(data["weight"]),
            Value(data["value"], context),
            Damage(data, context),
            propertyNames.Select(Token).ToList(),
            propertyNames.Count == 0 ? null : string.Join(", ", propertyNames.Select(Capitalize))));
    }

    private static string ItemType(JsonObject data, string context)
    {
        if (String(data["type"]) is { } code)
        {
            var bare = WithoutSource(code);
            return Types.TryGetValue(bare, out var type) ? type : throw new ImportException($"{context}: unknown item type '{code}'.");
        }

        if (data["wondrous"]?.GetValue<bool>() == true)
        {
            return "Wondrous Item";
        }

        if (data["staff"]?.GetValue<bool>() == true)
        {
            return "Staff";
        }

        return "Other";
    }

    // Values are stored in copper pieces; a few trade goods are worth a fraction of a copper.
    private static long? Value(JsonNode? node, string context)
    {
        var value = Decimal(node);
        return value switch
        {
            null => null,
            < 0 => throw new ImportException($"{context}: negative value."),
            _ => (long)Math.Round(value.Value, MidpointRounding.AwayFromZero),
        };
    }

    private static string? Damage(JsonObject data, string context)
    {
        if (String(data["dmg1"]) is not { } dice)
        {
            return null;
        }

        var type = String(data["dmgType"]);
        if (type is null)
        {
            return dice;
        }

        return DamageTypes.TryGetValue(type, out var name)
            ? string.Create(CultureInfo.InvariantCulture, $"{dice} {name}")
            : throw new ImportException($"{context}: unknown damage type '{type}'.");
    }
}
