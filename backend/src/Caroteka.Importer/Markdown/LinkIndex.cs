using Caroteka.Domain;
using Caroteka.Domain.Compendium;

namespace Caroteka.Importer.Markdown;

internal sealed record LinkTarget(CompendiumCategory Category, string Key, string Language, bool IsSrd, string Source);

// The official records a description may link to. Built from the rows of an import or from the database,
// so both paths resolve a reference to the same deterministic id.
internal sealed class LinkIndex
{
    private readonly Dictionary<(CompendiumCategory Category, string Key, string Language), bool> _isSrd = [];
    private readonly Dictionary<(CompendiumCategory Category, string Code), string> _keysByCode = [];

    public LinkIndex(IEnumerable<LinkTarget> targets)
    {
        var ordered = targets
            .Where(target => !CompendiumKey.IsHomebrew(target.Key))
            .OrderBy(target => target.Key, StringComparer.Ordinal)
            .ThenBy(target => target.Language, StringComparer.Ordinal);

        foreach (var target in ordered)
        {
            _isSrd[(target.Category, target.Key, target.Language)] = target.IsSrd;
            if (target.Category is CompendiumCategory.Book or CompendiumCategory.Adventure)
            {
                _keysByCode.TryAdd((target.Category, target.Source.ToLowerInvariant()), target.Key);
            }
        }
    }

    public static string? KeyOf(string name, string source)
    {
        try
        {
            return $"{CompendiumKey.Slugify(name)}|{CompendiumKey.Slugify(source)}";
        }
        catch (DomainException)
        {
            return null;
        }
    }

    // Books and adventures are referenced by their code ("{@book Player's Handbook|PHB}"), not by name.
    public string? KeyOfCode(CompendiumCategory category, string code) =>
        _keysByCode.GetValueOrDefault((category, code.Trim().ToLowerInvariant()));

    // A Czech description prefers the Czech record and falls back to the English one. Text of an SRD record
    // may only link to SRD records, so a public SRD-only deployment never serves a link to a hidden record.
    public Guid? Resolve(CompendiumCategory category, string key, string language, bool srdOnly)
    {
        string[] languages = language == CompendiumLanguage.English
            ? [CompendiumLanguage.English]
            : [language, CompendiumLanguage.English];

        foreach (var candidate in languages)
        {
            if (_isSrd.TryGetValue((category, key, candidate), out var isSrd) && (!srdOnly || isSrd))
            {
                return CompendiumId.Create(category, key, candidate);
            }
        }

        return null;
    }
}
