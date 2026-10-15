using System.Text;
using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

// SRD 5.1 renames some content ("Melf's Acid Arrow" -> "Acid Arrow"). Text of an SRD record must use
// the SRD names, so references such as "{@spell melf's acid arrow}" are rewritten to the alias.
internal sealed class SrdReferences
{
    // Reference tag -> record kinds it points to, and the source 5e.tools assumes when the tag omits it.
    private static readonly Dictionary<string, (string[] Kinds, string DefaultSource)> Tags = new(StringComparer.Ordinal)
    {
        ["spell"] = (["spell"], "phb"),
        ["creature"] = (["monster"], "mm"),
        ["item"] = (["item", "baseitem"], "dmg"),
        ["condition"] = (["condition"], "phb"),
        ["disease"] = (["disease"], "dmg"),
        ["status"] = (["status"], "phb"),
        ["race"] = (["race"], "phb"),
        ["background"] = (["background"], "phb"),
        ["feat"] = (["feat"], "phb"),
        ["class"] = (["class"], "phb"),
    };

    // "tag|name|source" (lower case) -> SRD name of an SRD record.
    private readonly Dictionary<string, string> _srdNames = new(StringComparer.Ordinal);

    public SrdReferences(FiveEToolsData data)
    {
        var tagsByKind = Tags
            .SelectMany(tag => tag.Value.Kinds.Select(kind => (Kind: kind, Tag: tag.Key)))
            .ToLookup(pair => pair.Kind, pair => pair.Tag, StringComparer.Ordinal);

        foreach (var record in data.Records.Values.SelectMany(records => records))
        {
            var name = record.Data["name"]?.GetValue<string>();
            var source = record.Data["source"]?.GetValue<string>();
            var srdName = record.Data["srd"] switch
            {
                JsonValue value when value.TryGetValue<string>(out var alias) && !string.IsNullOrWhiteSpace(alias) => alias,
                JsonValue value when value.TryGetValue<bool>(out var flag) && flag => name,
                _ => null,
            };

            if (name is null || source is null || srdName is null)
            {
                continue;
            }

            foreach (var tag in tagsByKind[record.Kind])
            {
                _srdNames[Key(tag, name, source)] = srdName;
            }
        }
    }

    // Rewrites reference tags to SRD names in every string of the document. References to content outside
    // the SRD cannot be rewritten and are passed to onNonSrd (e.g. "spell: Tasha's Hideous Laughter|PHB").
    public void Apply(JsonNode? node, Action<string> onNonSrd)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var property in obj.Select(pair => pair.Key).ToList())
                {
                    if (obj[property] is JsonValue value && value.TryGetValue<string>(out var text))
                    {
                        obj[property] = Rewrite(text, onNonSrd);
                    }
                    else
                    {
                        Apply(obj[property], onNonSrd);
                    }
                }

                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue value && value.TryGetValue<string>(out var text))
                    {
                        array[i] = Rewrite(text, onNonSrd);
                    }
                    else
                    {
                        Apply(array[i], onNonSrd);
                    }
                }

                break;
        }
    }

    public string Rewrite(string text, Action<string> onNonSrd)
    {
        if (!text.Contains("{@", StringComparison.Ordinal))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var (segment, isTag) in TaggedText.Split(text))
        {
            builder.Append(isTag ? RewriteTag(segment, onNonSrd) : segment);
        }

        return builder.ToString();
    }

    private string RewriteTag(string tag, Action<string> onNonSrd)
    {
        var inner = tag[2..^1];
        var space = inner.IndexOf(' ', StringComparison.Ordinal);
        if (space < 0)
        {
            return tag;
        }

        var name = inner[..space];
        var body = inner[(space + 1)..];
        if (!Tags.TryGetValue(name, out var target))
        {
            return "{@" + name + " " + Rewrite(body, onNonSrd) + "}";
        }

        var parts = body.Split('|');
        var source = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1] : target.DefaultSource;
        if (!_srdNames.TryGetValue(Key(name, parts[0], source), out var srdName))
        {
            onNonSrd($"{name}: {parts[0]}|{source.ToUpperInvariant()}");
            return tag;
        }

        parts[0] = srdName;
        return "{@" + name + " " + string.Join('|', parts) + "}";
    }

    private static string Key(string tag, string name, string source) =>
        $"{tag}|{name.Trim().ToLowerInvariant()}|{source.Trim().ToLowerInvariant()}";
}
