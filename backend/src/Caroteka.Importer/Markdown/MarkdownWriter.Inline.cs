using System.Text;
using System.Text.RegularExpressions;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;

namespace Caroteka.Importer.Markdown;

// Inline 5e.tools tags ("{@spell fireball|phb}", "{@damage 8d6}") to Markdown.
internal sealed partial class MarkdownWriter
{
    // Reference tag -> collection, and the source 5e.tools assumes when the tag omits it (as in SrdReferences).
    private static readonly Dictionary<string, (CompendiumCategory Category, string DefaultSource)> ReferenceTags = new(StringComparer.Ordinal)
    {
        ["spell"] = (CompendiumCategory.Spell, "phb"),
        ["creature"] = (CompendiumCategory.Monster, "mm"),
        ["item"] = (CompendiumCategory.Item, "dmg"),
        ["condition"] = (CompendiumCategory.Condition, "phb"),
        ["disease"] = (CompendiumCategory.Condition, "dmg"),
        ["status"] = (CompendiumCategory.Condition, "phb"),
        ["feat"] = (CompendiumCategory.Feat, "phb"),
        ["race"] = (CompendiumCategory.Race, "phb"),
        ["class"] = (CompendiumCategory.Class, "phb"),
        ["background"] = (CompendiumCategory.Background, "phb"),
    };

    // Index of the display text in tags whose display is not the usual third part.
    private static readonly Dictionary<string, int> DisplayPart = new(StringComparer.Ordinal)
    {
        ["filter"] = 0, ["link"] = 0, ["5etools"] = 0, ["color"] = 0, ["footnote"] = 0,
        ["quickref"] = 4, ["deity"] = 3, ["card"] = 3, ["classFeature"] = 5, ["subclassFeature"] = 7,
    };

    private const string Escaped = "\\`*_[]<>|~&";

    public string Inline(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var (segment, isTag) in TaggedText.Split(text))
        {
            builder.Append(isTag ? Tag(segment) : Plain(segment));
        }

        return builder.ToString();
    }

    private string Plain(string text)
    {
        var flattened = LineBreak().Replace(text, " ");
        if (_labels.IsCzech)
        {
            flattened = Dice().Replace(flattened, "${count}k${faces}");
            flattened = DifficultyClass().Replace(flattened, "SO ${value}");
        }

        var builder = new StringBuilder(flattened.Length);
        foreach (var character in flattened)
        {
            if (Escaped.Contains(character, StringComparison.Ordinal))
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    private string Tag(string tag)
    {
        var inner = tag[2..^1];
        var space = inner.IndexOf(' ', StringComparison.Ordinal);
        var name = space < 0 ? inner : inner[..space];
        var body = space < 0 ? string.Empty : inner[(space + 1)..];
        var parts = SplitParts(body);
        string Part(int index) => index < parts.Count ? parts[index] : string.Empty;
        string DisplayOr(int index, string fallback) => Part(index).Length > 0 ? Inline(Part(index)) : fallback;

        return name switch
        {
            "b" or "bold" => Emphasis("**", body),
            "i" or "italic" => Emphasis("*", body),
            "s" or "strike" => Emphasis("~~", body),
            "dice" or "damage" or "autodice" => DisplayOr(1, Plain(Part(0))),
            "scaledice" or "scaledamage" => DisplayOr(4, Plain(Part(2).Length > 0 ? Part(2) : Part(0))),
            "hit" or "d20" => DisplayOr(1, Plain(Signed(Part(0)))),
            "dc" => DisplayOr(1, Plain($"{_labels.Dc} {Part(0)}")),
            "chance" => DisplayOr(1, Plain(Part(0) + _labels.Percent)),
            "recharge" => Plain(Part(0).Length == 0 ? $"({_labels.Recharge} 6)" : $"({_labels.Recharge} {Part(0)}–6)"),
            "h" => $"*{_labels.Hit}* ",
            "atk" => $"*{Plain(AttackLabel(Part(0)))}*",
            "book" => Reference(name, CompendiumCategory.Book, Part(0), _links.KeyOfCode(CompendiumCategory.Book, Part(1)), Part(1).Trim().ToUpperInvariant()),
            "adventure" => Reference(name, CompendiumCategory.Adventure, Part(0), _links.KeyOfCode(CompendiumCategory.Adventure, Part(1)), Part(1).Trim().ToUpperInvariant()),
            _ when ReferenceTags.TryGetValue(name, out var target) => NamedReference(name, target.Category, target.DefaultSource, parts),
            _ when DisplayPart.TryGetValue(name, out var index) => DisplayOr(index, Inline(Part(0))),
            _ => DisplayOr(2, Inline(Part(0))),
        };
    }

    private string Emphasis(string marker, string body)
    {
        var content = Inline(body).Trim();
        return content.Length == 0 ? string.Empty : marker + content + marker;
    }

    private string NamedReference(string tag, CompendiumCategory category, string defaultSource, List<string> parts)
    {
        var name = parts[0].Trim();
        var source = parts.Count > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : defaultSource;
        var display = parts.Count > 2 && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2] : name;
        return Reference(tag, category, display, LinkIndex.KeyOf(name, source), $"{name}|{source.ToUpperInvariant()}");
    }

    private string Reference(string tag, CompendiumCategory category, string display, string? key, string reported)
    {
        var text = Inline(display);
        var id = key is null ? null : _links.Resolve(category, key, _language, srdOnly: _isSrd);
        if (id is null)
        {
            if (_isSrd)
            {
                _onNonSrdReference?.Invoke($"{tag}: {reported}");
            }

            return text;
        }

        return $"[{text}](/{RouteSegment(category)}/{id})";
    }

    private string AttackLabel(string kinds)
    {
        var tokens = kinds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var melee = tokens.Any(token => token.StartsWith('m'));
        var ranged = tokens.Any(token => token.StartsWith('r'));
        var spell = tokens.Any(token => token.EndsWith('s'));
        var range = melee && ranged ? _labels.MeleeOrRanged : ranged ? _labels.Ranged : _labels.Melee;
        return _labels.Attack(range, spell);
    }

    private static string Signed(string value)
    {
        var trimmed = value.Trim();
        return trimmed.StartsWith('-') || trimmed.StartsWith('+') ? trimmed : "+" + trimmed;
    }

    // Splits "name|source|display" on the pipes that are not inside a nested tag.
    private static List<string> SplitParts(string body)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < body.Length; i++)
        {
            switch (body[i])
            {
                case '{':
                    depth++;
                    break;
                case '}':
                    depth--;
                    break;
                case '|' when depth == 0:
                    parts.Add(body[start..i]);
                    start = i + 1;
                    break;
            }
        }

        parts.Add(body[start..]);
        return parts;
    }

    public static string RouteSegment(CompendiumCategory category) => category switch
    {
        CompendiumCategory.Spell => "spells",
        CompendiumCategory.Monster => "monsters",
        CompendiumCategory.Item => "items",
        CompendiumCategory.Class => "classes",
        CompendiumCategory.Race => "races",
        CompendiumCategory.Background => "backgrounds",
        CompendiumCategory.Feat => "feats",
        CompendiumCategory.Condition => "conditions",
        CompendiumCategory.Book => "books",
        CompendiumCategory.Adventure => "adventures",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
    };

    [GeneratedRegex(@"\s*[\r\n]+\s*")]
    private static partial Regex LineBreak();

    // "8d6", "1d20+5" and a bare "d20"; letters or digits around the match mean it is part of a word.
    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?<count>\d*)d(?<faces>\d+)(?![\p{L}\p{N}])")]
    private static partial Regex Dice();

    [GeneratedRegex(@"\bDC\s+(?<value>\d+)")]
    private static partial Regex DifficultyClass();
}
