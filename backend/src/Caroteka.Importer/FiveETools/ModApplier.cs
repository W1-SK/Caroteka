using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Caroteka.Importer.FiveETools;

// Applies a 5e.tools "_mod" block: per-property array/text operations plus root ("_") and
// all-properties ("*") operations. Every mode found in the source data is handled; anything else
// fails the import instead of being skipped.
internal static partial class ModApplier
{
    private const string AllProperties = "*";
    private const string Root = "_";

    private static readonly string[] DefaultTextProps = ["", "entries", "headerEntries", "footerEntries"];

    private static readonly string[] SizeOrder = ["T", "S", "M", "L", "H", "G"];

    private static readonly Dictionary<string, string> SkillAbilities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["acrobatics"] = "dex", ["animal handling"] = "wis", ["arcana"] = "int", ["athletics"] = "str",
        ["deception"] = "cha", ["history"] = "int", ["insight"] = "wis", ["intimidation"] = "cha",
        ["investigation"] = "int", ["medicine"] = "wis", ["nature"] = "int", ["perception"] = "wis",
        ["performance"] = "cha", ["persuasion"] = "cha", ["religion"] = "int", ["sleight of hand"] = "dex",
        ["stealth"] = "dex", ["survival"] = "wis",
    };

    public static void Apply(JsonObject target, JsonObject mods, string context)
    {
        foreach (var (property, value) in mods.ToList())
        {
            if (value is JsonValue text && text.TryGetValue<string>(out var command))
            {
                if (command != "remove")
                {
                    throw new ImportException($"{context}: unknown _mod command '{command}' on '{property}'.");
                }

                target.Remove(property);
                continue;
            }

            var operations = value switch
            {
                JsonArray array => array.Select(node => node as JsonObject).ToList(),
                JsonObject single => [single],
                _ => throw new ImportException($"{context}: malformed _mod entry for '{property}'."),
            };

            foreach (var operation in operations)
            {
                if (operation is null)
                {
                    throw new ImportException($"{context}: malformed _mod operation for '{property}'.");
                }

                ApplyOperation(target, property, operation, $"{context} _mod.{property}");
            }
        }
    }

    private static void ApplyOperation(JsonObject target, string property, JsonObject operation, string context)
    {
        var mode = operation["mode"]?.GetValue<string>()
            ?? throw new ImportException($"{context}: operation without mode.");

        if (property == Root)
        {
            ApplyRootOperation(target, mode, operation, context);
            return;
        }

        if (property == AllProperties)
        {
            if (mode != "replaceTxt")
            {
                throw new ImportException($"{context}: unsupported mode '{mode}' for '*'.");
            }

            foreach (var (name, value) in target.ToList())
            {
                if (!name.StartsWith('_') && value is JsonArray)
                {
                    ReplaceText(target, name, operation);
                }
            }

            return;
        }

        switch (mode)
        {
            case "appendArr":
                ArrayOf(target, property, create: true).AddRange(Items(operation, context));
                break;
            case "prependArr":
                Insert(ArrayOf(target, property, create: true), 0, Items(operation, context));
                break;
            case "appendIfNotExistsArr":
                var existing = ArrayOf(target, property, create: true);
                foreach (var item in Items(operation, context))
                {
                    if (!existing.Any(node => JsonNode.DeepEquals(node, item)))
                    {
                        existing.Add(item);
                    }
                }

                break;
            case "insertArr":
                var array = ArrayOf(target, property, create: true);
                var index = operation["index"]?.GetValue<int>() ?? throw new ImportException($"{context}: insertArr without index.");

                // Same semantics as JavaScript's splice: negative indexes count from the end.
                var position = index < 0 ? Math.Max(array.Count + index, 0) : Math.Min(index, array.Count);
                Insert(array, position, Items(operation, context));
                break;
            case "replaceArr":
                ReplaceArray(target, property, operation, context);
                break;
            case "removeArr":
                RemoveFromArray(target, property, operation, context);
                break;
            case "renameArr":
                RenameInArray(target, property, operation, context);
                break;
            case "replaceTxt":
                ReplaceText(target, property, operation);
                break;
            case "scalarAddHit":
                RewriteNumbers(target[property], HitTag(), Scalar(operation, context));
                break;
            case "scalarAddDc":
                RewriteNumbers(target[property], DcTag(), Scalar(operation, context));
                break;
            case "scalarAddProp":
                ScalarAddProp(target, property, operation, context);
                break;
            case "scalarMultProp":
                ScalarMultProp(target, property, operation, context);
                break;
            case "prefixSuffixStringProp":
                PrefixSuffix(target, property, operation, context);
                break;
            default:
                throw new ImportException($"{context}: unsupported _mod mode '{mode}'.");
        }
    }

    private static void ApplyRootOperation(JsonObject target, string mode, JsonObject operation, string context)
    {
        switch (mode)
        {
            case "addSkills":
                AddSkills(target, operation, context);
                break;
            case "addSenses":
                AddSenses(target, operation, context);
                break;
            case "addSpells":
                ChangeSpells(target, operation, context, SpellChange.Add);
                break;
            case "removeSpells":
                ChangeSpells(target, operation, context, SpellChange.Remove);
                break;
            case "replaceSpells":
                ChangeSpells(target, operation, context, SpellChange.Replace);
                break;
            case "setProp":
                SetProp(target, operation, context);
                break;
            case "maxSize":
                MaxSize(target, operation, context);
                break;
            case "scalarMultXp":
                ScalarMultXp(target, operation, context);
                break;
            default:
                throw new ImportException($"{context}: unsupported root _mod mode '{mode}'.");
        }
    }

    private static JsonArray ArrayOf(JsonObject target, string property, bool create)
    {
        switch (target[property])
        {
            case JsonArray array:
                return array;
            case null when create:
                var created = new JsonArray();
                target[property] = created;
                return created;
            case null:
                throw new ImportException($"Property '{property}' does not exist.");
            default:
                throw new ImportException($"Property '{property}' is not an array.");
        }
    }

    private static List<JsonNode?> Items(JsonObject operation, string context) => operation["items"] switch
    {
        JsonArray array => array.Select(node => node?.DeepClone()).ToList(),
        null => throw new ImportException($"{context}: operation without items."),
        var single => [single.DeepClone()],
    };

    private static void Insert(JsonArray array, int index, List<JsonNode?> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            array.Insert(index + i, items[i]);
        }
    }

    private static void AddRange(this JsonArray array, IEnumerable<JsonNode?> items)
    {
        foreach (var item in items)
        {
            array.Add(item);
        }
    }

    private static int IndexOfName(JsonArray array, string name)
    {
        for (var i = 0; i < array.Count; i++)
        {
            var node = array[i];
            if ((node is JsonValue value && value.TryGetValue<string>(out var text) && text == name)
                || (node is JsonObject obj && obj["name"] is JsonValue nameValue
                    && nameValue.TryGetValue<string>(out var objName) && objName == name))
            {
                return i;
            }
        }

        return -1;
    }

    private static void ReplaceArray(JsonObject target, string property, JsonObject operation, string context)
    {
        var array = target[property] as JsonArray
            ?? throw new ImportException($"{context}: replaceArr on missing array '{property}'.");

        var index = operation["replace"] switch
        {
            JsonObject selector when selector["index"] is not null => selector["index"]!.GetValue<int>(),
            JsonValue value when value.TryGetValue<string>(out var name) => IndexOfName(array, name),
            _ => throw new ImportException($"{context}: unsupported replaceArr selector."),
        };

        if (index < 0 || index >= array.Count)
        {
            throw new ImportException($"{context}: replaceArr target '{operation["replace"]?.ToJsonString()}' not found.");
        }

        array.RemoveAt(index);
        Insert(array, index, Items(operation, context));
    }

    private static void RemoveFromArray(JsonObject target, string property, JsonObject operation, string context)
    {
        var force = operation["force"]?.GetValue<bool>() ?? false;
        if (target[property] is not JsonArray array)
        {
            if (force)
            {
                return;
            }

            throw new ImportException($"{context}: removeArr on missing array '{property}'.");
        }

        if (operation["names"] is { } names)
        {
            var list = names is JsonArray nameArray
                ? nameArray.Select(node => node!.GetValue<string>()).ToList()
                : [names.GetValue<string>()];

            foreach (var name in list)
            {
                var index = IndexOfName(array, name);
                if (index < 0)
                {
                    if (force)
                    {
                        continue;
                    }

                    throw new ImportException($"{context}: removeArr target '{name}' not found.");
                }

                array.RemoveAt(index);
            }
        }
        else
        {
            foreach (var item in Items(operation, context))
            {
                var index = array.ToList().FindIndex(node => JsonNode.DeepEquals(node, item));
                if (index < 0)
                {
                    if (force)
                    {
                        continue;
                    }

                    throw new ImportException($"{context}: removeArr item {item?.ToJsonString()} not found.");
                }

                array.RemoveAt(index);
            }
        }

        if (array.Count == 0)
        {
            target.Remove(property);
        }
    }

    private static void RenameInArray(JsonObject target, string property, JsonObject operation, string context)
    {
        var array = target[property] as JsonArray
            ?? throw new ImportException($"{context}: renameArr on missing array '{property}'.");
        var renames = operation["renames"] switch
        {
            JsonArray list => list.OfType<JsonObject>().ToList(),
            JsonObject single => [single],
            _ => throw new ImportException($"{context}: renameArr without renames."),
        };

        foreach (var rename in renames)
        {
            var from = rename["rename"]!.GetValue<string>();
            var index = IndexOfName(array, from);
            if (index < 0 || array[index] is not JsonObject entry)
            {
                throw new ImportException($"{context}: renameArr target '{from}' not found.");
            }

            entry["name"] = rename["with"]!.GetValue<string>();
        }
    }

    private static void ReplaceText(JsonObject target, string property, JsonObject operation)
    {
        var options = RegexOptions.CultureInvariant;
        var flags = operation["flags"]?.GetValue<string>() ?? string.Empty;
        if (flags.Contains('i', StringComparison.Ordinal))
        {
            options |= RegexOptions.IgnoreCase;
        }

        if (flags.Contains('m', StringComparison.Ordinal))
        {
            options |= RegexOptions.Multiline;
        }

        var pattern = new Regex(operation["replace"]!.GetValue<string>(), options, TimeSpan.FromSeconds(1));
        var replacement = operation["with"]!.GetValue<string>();
        var tagInsensitive = operation["tagInsensitive"]?.GetValue<bool>() ?? false;
        var props = operation["props"] is JsonArray list
            ? list.Select(node => node?.GetValue<string>() ?? string.Empty).ToArray()
            : DefaultTextProps;

        string Replace(string text) => tagInsensitive
            ? pattern.Replace(text, replacement)
            : TaggedText.ReplaceOutsideTags(text, pattern, replacement);

        switch (target[property])
        {
            case JsonValue value when value.TryGetValue<string>(out var text):
                target[property] = Replace(text);
                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue item && item.TryGetValue<string>(out var itemText))
                    {
                        if (props.Contains(string.Empty))
                        {
                            array[i] = Replace(itemText);
                        }
                    }
                    else if (array[i] is JsonObject entry)
                    {
                        foreach (var prop in props.Where(p => p.Length > 0))
                        {
                            if (entry[prop] is JsonValue propValue && propValue.TryGetValue<string>(out var propText))
                            {
                                entry[prop] = Replace(propText);
                            }
                            else
                            {
                                MapStrings(entry[prop], Replace);
                            }
                        }
                    }
                }

                break;
        }
    }

    // Rewrites every string below the node in place; only a bare string node is returned as a new value.
    private static JsonNode? MapStrings(JsonNode? node, Func<string, string> map)
    {
        switch (node)
        {
            case JsonValue value when value.TryGetValue<string>(out var text):
                return JsonValue.Create(map(text));
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue item && item.TryGetValue<string>(out var itemText))
                    {
                        array[i] = map(itemText);
                    }
                    else
                    {
                        MapStrings(array[i], map);
                    }
                }

                return array;
            case JsonObject obj:
                foreach (var (key, child) in obj.ToList())
                {
                    if (child is JsonValue item && item.TryGetValue<string>(out var itemText))
                    {
                        obj[key] = map(itemText);
                    }
                    else
                    {
                        MapStrings(child, map);
                    }
                }

                return obj;
            default:
                return node;
        }
    }

    private static void RewriteNumbers(JsonNode? node, Regex tag, int scalar)
    {
        if (node is null)
        {
            return;
        }

        MapStrings(node, text => tag.Replace(text, match =>
        {
            var number = int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture) + scalar;
            return match.Value.Replace(match.Groups["n"].Value, number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }));
    }

    private static int Scalar(JsonObject operation, string context) =>
        operation["scalar"]?.GetValue<int>() ?? throw new ImportException($"{context}: operation without scalar.");

    private static void ScalarAddProp(JsonObject target, string property, JsonObject operation, string context)
    {
        if (target[property] is not JsonObject obj)
        {
            return;
        }

        var scalar = Scalar(operation, context);
        var prop = operation["prop"]?.GetValue<string>() ?? throw new ImportException($"{context}: scalarAddProp without prop.");
        var keys = prop == AllProperties ? obj.Select(pair => pair.Key).ToList() : [prop];

        foreach (var key in keys)
        {
            var current = obj[key] switch
            {
                JsonValue value when value.TryGetValue<int>(out var number) => number,
                JsonValue value when value.TryGetValue<string>(out var text)
                    && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed) => parsed,
                _ => (int?)null,
            };

            if (current is not null)
            {
                var sum = current.Value + scalar;
                obj[key] = sum >= 0 ? $"+{sum}" : sum.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    private static void ScalarMultProp(JsonObject target, string property, JsonObject operation, string context)
    {
        if (target[property] is not JsonObject obj)
        {
            return;
        }

        var prop = operation["prop"]!.GetValue<string>();
        var scalar = operation["scalar"]?.GetValue<double>() ?? throw new ImportException($"{context}: operation without scalar.");
        if (obj[prop] is JsonValue value && value.TryGetValue<double>(out var number))
        {
            var result = number * scalar;
            if (operation["floor"]?.GetValue<bool>() == true)
            {
                obj[prop] = (int)Math.Floor(result);
            }
            else
            {
                obj[prop] = result;
            }
        }
    }

    private static void PrefixSuffix(JsonObject target, string property, JsonObject operation, string context)
    {
        if (target[property] is not JsonObject obj)
        {
            return;
        }

        var prop = operation["prop"]?.GetValue<string>() ?? throw new ImportException($"{context}: operation without prop.");
        if (obj[prop] is JsonValue value && value.TryGetValue<string>(out var text))
        {
            obj[prop] = $"{operation["prefix"]?.GetValue<string>()}{text}{operation["suffix"]?.GetValue<string>()}";
        }
    }

    private static void AddSkills(JsonObject target, JsonObject operation, string context)
    {
        var skills = operation["skills"] as JsonObject ?? throw new ImportException($"{context}: addSkills without skills.");
        var proficiency = ProficiencyBonus(ChallengeRating.Parse(target["cr"]));
        var targetSkills = target["skill"] as JsonObject ?? [];
        target["skill"] = targetSkills;

        foreach (var (skill, level) in skills)
        {
            if (!SkillAbilities.TryGetValue(skill, out var ability))
            {
                throw new ImportException($"{context}: unknown skill '{skill}'.");
            }

            var score = target[ability]?.GetValue<int>() ?? throw new ImportException($"{context}: missing ability '{ability}'.");
            var total = (int)Math.Floor((score - 10) / 2.0) + (proficiency * level!.GetValue<int>());
            var existing = targetSkills[skill]?.GetValue<string>();
            if (existing is null || int.Parse(existing, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) < total)
            {
                targetSkills[skill] = total >= 0 ? $"+{total}" : total.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    private static int ProficiencyBonus(decimal? challengeRating) =>
        challengeRating is null or < 5m ? 2 : 2 + (int)((challengeRating.Value - 1m) / 4m);

    private static void AddSenses(JsonObject target, JsonObject operation, string context)
    {
        var senses = operation["senses"] switch
        {
            JsonArray list => list.OfType<JsonObject>().ToList(),
            JsonObject single => [single],
            _ => throw new ImportException($"{context}: addSenses without senses."),
        };
        var targetSenses = target["senses"] as JsonArray ?? [];
        target["senses"] = targetSenses;

        foreach (var sense in senses)
        {
            var type = sense["type"]!.GetValue<string>();
            var range = sense["range"]!.GetValue<int>();
            var index = targetSenses.ToList().FindIndex(node =>
                node is JsonValue value && value.TryGetValue<string>(out var text)
                && text.StartsWith(type, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                targetSenses.Add($"{type} {range} ft.");
                continue;
            }

            var match = SenseRange().Match(targetSenses[index]!.GetValue<string>());
            if (match.Success && int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) < range)
            {
                targetSenses[index] = $"{type} {range} ft.";
            }
        }
    }

    private enum SpellChange
    {
        Add,
        Remove,
        Replace,
    }

    private static void ChangeSpells(JsonObject target, JsonObject operation, string context, SpellChange change)
    {
        var spellcasting = (target["spellcasting"] as JsonArray)?.FirstOrDefault() as JsonObject
            ?? throw new ImportException($"{context}: spell change on a creature without spellcasting.");

        foreach (var (key, value) in operation)
        {
            if (key == "mode")
            {
                continue;
            }

            if (key == "spells")
            {
                var levels = spellcasting["spells"] as JsonObject ?? [];
                spellcasting["spells"] = levels;
                foreach (var (level, levelChange) in (JsonObject)value!)
                {
                    if (change == SpellChange.Add)
                    {
                        var addition = (JsonObject)levelChange!;
                        if (levels[level] is JsonObject existing)
                        {
                            ChangeList(ListOf(existing, "spells"), addition["spells"], change, context);
                        }
                        else
                        {
                            levels[level] = addition.DeepClone();
                        }
                    }
                    else
                    {
                        var existing = levels[level] as JsonObject
                            ?? throw new ImportException($"{context}: spell level {level} not found.");
                        var list = change == SpellChange.Replace ? levelChange : (levelChange as JsonObject)?["spells"] ?? levelChange;
                        ChangeList(ListOf(existing, "spells"), list, change, context);
                    }
                }
            }
            else if (value is JsonArray)
            {
                ChangeList(ListOf(spellcasting, key), value, change, context);
            }
            else if (value is JsonObject frequencies)
            {
                var targetFrequencies = spellcasting[key] as JsonObject ?? [];
                spellcasting[key] = targetFrequencies;
                foreach (var (frequency, list) in frequencies)
                {
                    if (change != SpellChange.Add && targetFrequencies[frequency] is null)
                    {
                        throw new ImportException($"{context}: spell frequency '{key}.{frequency}' not found.");
                    }

                    ChangeList(ListOf(targetFrequencies, frequency), list, change, context);
                }
            }
            else
            {
                throw new ImportException($"{context}: unsupported spell change '{key}'.");
            }
        }
    }

    private static JsonArray ListOf(JsonObject owner, string key)
    {
        if (owner[key] is JsonArray array)
        {
            return array;
        }

        var created = new JsonArray();
        owner[key] = created;
        return created;
    }

    private static void ChangeList(JsonArray list, JsonNode? change, SpellChange mode, string context)
    {
        var entries = change as JsonArray ?? throw new ImportException($"{context}: spell change is not a list.");
        foreach (var entry in entries)
        {
            switch (mode)
            {
                case SpellChange.Add:
                    list.Add(entry?.DeepClone());
                    break;
                case SpellChange.Remove:
                    var removeAt = list.ToList().FindIndex(node => JsonNode.DeepEquals(node, entry));
                    if (removeAt < 0)
                    {
                        throw new ImportException($"{context}: spell {entry?.ToJsonString()} to remove not found.");
                    }

                    list.RemoveAt(removeAt);
                    break;
                case SpellChange.Replace:
                    var replacement = (JsonObject)entry!;
                    var replaceAt = list.ToList().FindIndex(node => JsonNode.DeepEquals(node, replacement["replace"]));
                    if (replaceAt < 0)
                    {
                        throw new ImportException($"{context}: spell {replacement["replace"]?.ToJsonString()} to replace not found.");
                    }

                    list.RemoveAt(replaceAt);
                    var with = replacement["with"] is JsonArray many
                        ? many.Select(node => node?.DeepClone()).ToList()
                        : [replacement["with"]?.DeepClone()];
                    Insert(list, replaceAt, with);
                    break;
            }
        }
    }

    private static void SetProp(JsonObject target, JsonObject operation, string context)
    {
        var path = operation["prop"]?.GetValue<string>()?.Split('.')
            ?? throw new ImportException($"{context}: setProp without prop.");
        var owner = target;
        foreach (var segment in path[..^1])
        {
            if (owner[segment] is not JsonObject next)
            {
                next = [];
                owner[segment] = next;
            }

            owner = next;
        }

        owner[path[^1]] = operation["value"]?.DeepClone();
    }

    private static void MaxSize(JsonObject target, JsonObject operation, string context)
    {
        var max = operation["max"]?.GetValue<string>() ?? throw new ImportException($"{context}: maxSize without max.");
        var maxIndex = Array.IndexOf(SizeOrder, max);
        if (maxIndex < 0 || target["size"] is not JsonArray sizes)
        {
            throw new ImportException($"{context}: maxSize cannot be applied.");
        }

        var clamped = sizes
            .Select(node => node!.GetValue<string>())
            .Select(size => Array.IndexOf(SizeOrder, size) > maxIndex ? max : size)
            .Distinct()
            .Select(size => (JsonNode?)JsonValue.Create(size))
            .ToArray();
        target["size"] = new JsonArray(clamped);
    }

    private static void ScalarMultXp(JsonObject target, JsonObject operation, string context)
    {
        var scalar = operation["scalar"]?.GetValue<double>() ?? throw new ImportException($"{context}: operation without scalar.");
        var rating = ChallengeRating.Text(target["cr"]);
        if (rating is null)
        {
            return;
        }

        var xp = ChallengeRating.ExperiencePoints(rating) * scalar;
        if (operation["floor"]?.GetValue<bool>() == true)
        {
            xp = Math.Floor(xp);
        }

        var cr = target["cr"] as JsonObject ?? new JsonObject { ["cr"] = rating };
        cr["xp"] = (int)xp;
        target["cr"] = cr;
    }

    [GeneratedRegex(@"\{@hit (?<n>[-+]?\d+)")]
    private static partial Regex HitTag();

    [GeneratedRegex(@"\{@dc (?<n>\d+)")]
    private static partial Regex DcTag();

    [GeneratedRegex(@"(\d+) ft")]
    private static partial Regex SenseRange();
}
