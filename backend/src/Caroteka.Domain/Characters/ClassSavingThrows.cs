using System.Globalization;
using System.Text;

namespace Caroteka.Domain.Characters;

public static class ClassSavingThrows
{
    public static readonly IReadOnlyList<string> Abilities =
        ["Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"];

    // Keys are lower-case and diacritic-free, so "Hraničář", "hranicar" and "RANGER" all resolve.
    private static readonly Dictionary<string, (string First, string Second)> ProficientSaves = new(StringComparer.Ordinal)
    {
        ["barbarian"] = ("Strength", "Constitution"),
        ["barbar"] = ("Strength", "Constitution"),
        ["bard"] = ("Dexterity", "Charisma"),
        ["cleric"] = ("Wisdom", "Charisma"),
        ["klerik"] = ("Wisdom", "Charisma"),
        ["druid"] = ("Intelligence", "Wisdom"),
        ["fighter"] = ("Strength", "Constitution"),
        ["bojovnik"] = ("Strength", "Constitution"),
        ["monk"] = ("Strength", "Dexterity"),
        ["mnich"] = ("Strength", "Dexterity"),
        ["paladin"] = ("Wisdom", "Charisma"),
        ["ranger"] = ("Strength", "Dexterity"),
        ["hranicar"] = ("Strength", "Dexterity"),
        ["rogue"] = ("Dexterity", "Intelligence"),
        ["tulak"] = ("Dexterity", "Intelligence"),
        ["zlodej"] = ("Dexterity", "Intelligence"),
        ["sorcerer"] = ("Constitution", "Charisma"),
        ["carodej"] = ("Constitution", "Charisma"),
        ["warlock"] = ("Wisdom", "Charisma"),
        ["cernokneznik"] = ("Wisdom", "Charisma"),
        ["wizard"] = ("Intelligence", "Wisdom"),
        ["kouzelnik"] = ("Intelligence", "Wisdom"),
    };

    public static List<SavingThrowEntry> CreateFor(string? className)
    {
        var saves = className is not null && ProficientSaves.TryGetValue(Normalize(className), out var found)
            ? found
            : default;

        return Abilities
            .Select(ability => new SavingThrowEntry
            {
                AbilityName = ability,
                IsProficient = ability == saves.First || ability == saves.Second,
            })
            .ToList();
    }

    private static string Normalize(string value)
    {
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}
