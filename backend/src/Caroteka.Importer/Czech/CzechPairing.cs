using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Caroteka.Domain;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;
using Caroteka.Importer.Mapping;
using Caroteka.Importer.Reporting;
using static Caroteka.Importer.Mapping.FiveEText;

namespace Caroteka.Importer.Czech;

// Pairs Czech translations with English records by (originalName, source). A translation may use
// either the 5e.tools name or the SRD name of a renamed record ("Melf's Acid Arrow" vs "Acid Arrow"),
// so both are indexed. The Czech row keeps the English numeric columns and filter tokens and takes
// its display text and data_json from the translation.
internal static partial class CzechPairing
{
    private static readonly Dictionary<string, string> ConditionTypes = new(StringComparer.Ordinal)
    {
        ["condition"] = "Stav", ["disease"] = "Nemoc", ["status"] = "Status",
    };

    public static List<ICompendiumRow> Build(
        CompendiumCategory category,
        IReadOnlyList<EnglishEntry> english,
        IReadOnlyList<CzechEntry> czech,
        bool translationIsSrd,
        SrdReferences srdReferences,
        ImportReport report)
    {
        var index = new Dictionary<string, EnglishEntry>(StringComparer.Ordinal);
        foreach (var entry in english.Where(entry => !entry.IsVersion))
        {
            foreach (var key in Keys(category, entry))
            {
                index.TryAdd(key, entry);
            }
        }

        var rows = new List<ICompendiumRow>();
        var paired = new HashSet<string>(StringComparer.Ordinal);
        foreach (var translation in czech)
        {
            var label = $"{translation.Name} ({translation.OriginalName}|{translation.Source})";
            EnglishEntry? match;
            try
            {
                match = index.GetValueOrDefault(Lookup(category, translation.OriginalName, translation.Source));
            }
            catch (DomainException)
            {
                match = null;
            }

            if (match is null)
            {
                report[category].CzechUnpaired.Add(label);
                continue;
            }

            if (!paired.Add(match.Row.Header.Key))
            {
                report.Fail(category, $"Czech entry {label} pairs with '{match.Row.Header.Key}', which already has a translation.");
                continue;
            }

            try
            {
                rows.Add(Translate(match, translation, translationIsSrd && match.Row.Header.IsSrd, srdReferences, report));
            }
            catch (DomainException exception)
            {
                report.Fail(category, $"Czech entry {label}: {exception.Message}");
            }
        }

        report[category].BuiltCzech = rows.Count;
        return rows;
    }

    private static IEnumerable<string> Keys(CompendiumCategory category, EnglishEntry entry)
    {
        var source = entry.Row.Header.Source;
        if (category == CompendiumCategory.Book)
        {
            yield return ((BookRow)entry.Row).Code.ToLowerInvariant();
            yield break;
        }

        yield return Lookup(category, entry.FiveEToolsName, source);
        if (entry.SrdName is not null)
        {
            yield return Lookup(category, entry.SrdName, source);
        }

        // Condition translations carry no source; within the 2014 rules each condition name is unique.
        if (category == CompendiumCategory.Condition && entry.Kind == "condition")
        {
            yield return Lookup(category, entry.FiveEToolsName, null);
        }
    }

    private static string Lookup(CompendiumCategory category, string name, string? source) => category == CompendiumCategory.Book
        ? name.ToLowerInvariant()
        : $"{CompendiumKey.Slugify(name)}|{source?.ToLowerInvariant()}";

    private static ICompendiumRow Translate(EnglishEntry match, CzechEntry translation, bool isSrd, SrdReferences srdReferences, ImportReport report)
    {
        var english = match.Row;
        var document = translation.Data;
        if (isSrd)
        {
            // A translation may name its source record by the 5e.tools name, which is not SRD text.
            document = (JsonObject)document.DeepClone();
            document["originalName"] = english.Header.Name;
            srdReferences.Apply(document, report.AddNonSrdReference);
        }

        var header = english.Header with
        {
            Language = CompendiumLanguage.Czech,
            Name = translation.Name,
            OriginalName = english.Header.Name,
            ContentOrigin = isSrd ? ContentOrigin.Srd : ContentOrigin.Full,
            IsSrd = isSrd,
            DataJson = DataJson.Serialize(document),
        };
        var data = translation.Data;

        return english switch
        {
            SpellRow spell => spell with
            {
                Header = header,
                School = Text(data, "school") ?? spell.School,
                CastingTime = Text(data, "castingTime") ?? spell.CastingTime,
                Range = Text(data, "range") ?? spell.Range,
                Components = Text(data, "components") ?? spell.Components,
                Duration = Text(data, "duration") ?? spell.Duration,
                ClassesDisplay = Text(data, "classes"),
                DamageTypesDisplay = null,
                SavingThrowDisplay = null,
            },
            MonsterRow monster => TranslateMonster(monster, header, data),
            ItemRow item => TranslateItem(item, header, data),
            ConditionRow condition => condition with
            {
                Header = header,
                ConditionType = ConditionTypes.GetValueOrDefault(condition.ConditionTypeToken, condition.ConditionType),
            },
            _ => english.WithHeader(header),
        };
    }

    private static MonsterRow TranslateMonster(MonsterRow monster, CompendiumEntryHeader header, System.Text.Json.Nodes.JsonObject data)
    {
        var size = monster.Size;
        var type = monster.Type;
        var alignment = monster.Alignment;

        // "Velká zrůda, zákonné zlo": size and type before the last comma, alignment after it.
        if (Text(data, "sizeType") is { } sizeType && sizeType.LastIndexOf(", ", StringComparison.Ordinal) is var comma and > 0)
        {
            var sizeAndType = sizeType[..comma].Trim();
            var space = sizeAndType.IndexOf(' ', StringComparison.Ordinal);
            if (space > 0)
            {
                size = sizeAndType[..space];
                type = sizeAndType[(space + 1)..];
            }

            alignment = sizeType[(comma + 2)..].Trim();
        }

        var formula = Text(data, "hp") is { } hp && Parenthesized().Match(hp) is { Success: true } match
            ? match.Groups[1].Value
            : monster.HitPointsFormula;

        return monster with
        {
            Header = header,
            Size = size,
            Type = type,
            Alignment = alignment,
            HitPointsFormula = formula,
            Speed = Text(data, "speed") ?? monster.Speed,
            Senses = null,
            Languages = null,
        };
    }

    private static ItemRow TranslateItem(ItemRow item, CompendiumEntryHeader header, System.Text.Json.Nodes.JsonObject data)
    {
        var match = Text(data, "typeRarity") is { } typeRarity ? TypeRarity().Match(typeRarity) : Match.Empty;
        if (!match.Success)
        {
            return item with { Header = header, AttunementRequirement = null, PropertiesDisplay = null };
        }

        var attunement = match.Groups["attunement"].Success ? match.Groups["attunement"].Value.Trim() : null;
        return item with
        {
            Header = header,
            ItemType = match.Groups["type"].Value.Trim(),
            Rarity = match.Groups["rarity"].Value.Trim(),
            AttunementRequirement = item.RequiresAttunement ? attunement : null,
            PropertiesDisplay = null,
        };
    }

    private static string? Text(System.Text.Json.Nodes.JsonObject data, string property) =>
        String(data[property]) is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    [GeneratedRegex(@"\(([^)]+)\)")]
    private static partial Regex Parenthesized();

    [GeneratedRegex(@"^(?<type>[^,]+),\s*(?<rarity>[^(]+?)\s*(?:\((?<attunement>[^)]*)\))?\s*$")]
    private static partial Regex TypeRarity();
}
