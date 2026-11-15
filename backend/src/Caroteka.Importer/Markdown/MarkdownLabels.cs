using System.Globalization;
using Caroteka.Domain.Compendium;

namespace Caroteka.Importer.Markdown;

// Fixed text the renderer adds around the source data, in the language of the rendered record.
internal sealed class MarkdownLabels
{
    public static readonly MarkdownLabels English = new()
    {
        SpecialTraits = "Special Traits",
        Actions = "Actions",
        BonusActions = "Bonus Actions",
        Reactions = "Reactions",
        LegendaryActions = "Legendary Actions",
        AtHigherLevels = "At Higher Levels",
        Dc = "DC",
        Hit = "Hit:",
        Recharge = "Recharge",
        Percent = " percent",
        AtWill = "At will",
        Cantrips = "Cantrips (at will)",
        Melee = "Melee",
        Ranged = "Ranged",
        MeleeOrRanged = "Melee or Ranged",
    };

    public static readonly MarkdownLabels Czech = new()
    {
        SpecialTraits = "Zvláštní vlastnosti",
        Actions = "Akce",
        BonusActions = "Bonusové akce",
        Reactions = "Reakce",
        LegendaryActions = "Legendární akce",
        AtHigherLevels = "Na vyšších úrovních",
        Dc = "SO",
        Hit = "Zásah:",
        Recharge = "Dobití",
        Percent = " %",
        AtWill = "Libovolně",
        Cantrips = "Triky (libovolně)",
        Melee = "na blízko",
        Ranged = "na dálku",
        MeleeOrRanged = "na blízko nebo na dálku",
    };

    private MarkdownLabels()
    {
    }

    public required string SpecialTraits { get; init; }

    public required string Actions { get; init; }

    public required string BonusActions { get; init; }

    public required string Reactions { get; init; }

    public required string LegendaryActions { get; init; }

    public required string AtHigherLevels { get; init; }

    public required string Dc { get; init; }

    public required string Hit { get; init; }

    public required string Recharge { get; init; }

    public required string Percent { get; init; }

    public required string AtWill { get; init; }

    public required string Cantrips { get; init; }

    public required string Melee { get; init; }

    public required string Ranged { get; init; }

    public required string MeleeOrRanged { get; init; }

    public bool IsCzech => ReferenceEquals(this, Czech);

    public static MarkdownLabels For(string language) => language == CompendiumLanguage.Czech ? Czech : English;

    public string Attack(string range, bool spell) => IsCzech
        ? $"Útok {range} {(spell ? "kouzlem" : "zbraní")}:"
        : $"{range} {(spell ? "Spell" : "Weapon")} Attack:";

    public string PerDay(string uses, bool each) => IsCzech
        ? $"{uses}/den{(each ? " každé" : string.Empty)}"
        : $"{uses}/day{(each ? " each" : string.Empty)}";

    public string SpellLevel(int level, int? slots)
    {
        if (IsCzech)
        {
            return slots is null
                ? string.Create(CultureInfo.InvariantCulture, $"{level}. úroveň")
                : string.Create(CultureInfo.InvariantCulture, $"{level}. úroveň (pozice: {slots})");
        }

        var ordinal = (level % 10, level % 100) switch
        {
            (1, not 11) => "st",
            (2, not 12) => "nd",
            (3, not 13) => "rd",
            _ => "th",
        };
        return slots is null
            ? string.Create(CultureInfo.InvariantCulture, $"{level}{ordinal} level")
            : string.Create(CultureInfo.InvariantCulture, $"{level}{ordinal} level ({slots} {(slots == 1 ? "slot" : "slots")})");
    }
}
