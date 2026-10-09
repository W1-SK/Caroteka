using System.Text;
using System.Text.RegularExpressions;

namespace Caroteka.Importer.FiveETools;

// 5e.tools text embeds inline tags such as "{@spell fireball|phb}" or "{@dc 13}"; tags may nest.
internal static class TaggedText
{
    // Applies the replacement only to the text outside tags, so a rename never rewrites a link target.
    public static string ReplaceOutsideTags(string text, Regex pattern, string replacement)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var (segment, isTag) in Split(text))
        {
            builder.Append(isTag ? segment : pattern.Replace(segment, replacement));
        }

        return builder.ToString();
    }

    public static string Strip(string text)
    {
        if (!text.Contains("{@", StringComparison.Ordinal))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var (segment, isTag) in Split(text))
        {
            builder.Append(isTag ? RenderTag(segment) : segment);
        }

        return builder.ToString();
    }

    private static string RenderTag(string tag)
    {
        // "{@name body}" -> name + body; the body itself may contain nested tags.
        var inner = tag[2..^1];
        var space = inner.IndexOf(' ', StringComparison.Ordinal);
        var name = space < 0 ? inner : inner[..space];
        var body = space < 0 ? string.Empty : Strip(inner[(space + 1)..]);
        var parts = body.Split('|');

        return name switch
        {
            "dc" => $"DC {parts[0]}",
            "hit" => parts[0].StartsWith('-') ? parts[0] : $"+{parts[0]}",
            "recharge" => string.IsNullOrEmpty(parts[0]) ? "(Recharge 6)" : $"(Recharge {parts[0]}–6)",
            "h" => "Hit: ",
            _ => parts.Length >= 3 && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2] : parts[0],
        };
    }

    private static IEnumerable<(string Segment, bool IsTag)> Split(string text)
    {
        var start = 0;
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] == '{' && index + 1 < text.Length && text[index + 1] == '@')
            {
                var end = FindTagEnd(text, index);
                if (end < 0)
                {
                    break;
                }

                if (index > start)
                {
                    yield return (text[start..index], false);
                }

                yield return (text[index..(end + 1)], true);
                index = start = end + 1;
                continue;
            }

            index++;
        }

        if (start < text.Length)
        {
            yield return (text[start..], false);
        }
    }

    private static int FindTagEnd(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                depth++;
            }
            else if (text[i] == '}' && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }
}
