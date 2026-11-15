using System.Globalization;
using System.Text;
using static System.FormattableString;
using Caroteka.Domain.Compendium;
using Caroteka.Importer.FiveETools;

namespace Caroteka.Importer.Reporting;

internal sealed class ImportReport
{
    private const int ExamplesPerReason = 5;

    private readonly Dictionary<CompendiumCategory, CategoryReport> _categories =
        Enum.GetValues<CompendiumCategory>().ToDictionary(category => category, _ => new CategoryReport());

    public List<string> Warnings { get; } = [];

    // References from SRD text to content outside the SRD; they stay as written and are listed for review.
    public SortedSet<string> NonSrdReferences { get; } = new(StringComparer.Ordinal);

    public void AddNonSrdReference(string reference) => NonSrdReferences.Add(reference);

    public bool HasFailures => _categories.Values.Any(category => category.Failures.Count > 0);

    public CategoryReport this[CompendiumCategory category] => _categories[category];

    public void Skip(CompendiumCategory category, string reason, string name)
    {
        var skipped = _categories[category].Skipped;
        if (!skipped.TryGetValue(reason, out var names))
        {
            skipped[reason] = names = [];
        }

        names.Add(name);
    }

    public void AddSourceWarnings(EditionPolicy edition)
    {
        if (edition.SourcesWithoutMetadata.Count > 0)
        {
            Warnings.Add(
                $"sources without publication date, treated as 2014 content: {string.Join(", ", edition.SourcesWithoutMetadata)}");
        }
    }

    public void Fail(CompendiumCategory category, string message) => _categories[category].Failures.Add(message);

    public string Render(bool dryRun)
    {
        var builder = new StringBuilder();
        builder.AppendLine(dryRun ? "Dry run: nothing was written." : "Import finished.");
        builder.AppendLine();
        builder.AppendLine(dryRun
            ? Invariant($"{"category",-11} {"built(en)",10} {"built(cs)",10} {"skipped",8} {"failed",7} {"cs unpaired",12}")
            : Invariant($"{"category",-11} {"imported",9} {"updated",8} {"unchanged",10} {"skipped",8} {"failed",7} {"cs unpaired",12} {"not in source",14}"));

        foreach (var (category, report) in _categories)
        {
            var skipped = report.Skipped.Values.Sum(names => names.Count);
            builder.AppendLine(dryRun
                ? Invariant($"{category.ToKeyword(),-11} {report.BuiltEnglish,10} {report.BuiltCzech,10} {skipped,8} {report.Failures.Count,7} {report.CzechUnpaired.Count,12}")
                : Invariant($"{category.ToKeyword(),-11} {report.Imported,9} {report.Updated,8} {report.Unchanged,10} {skipped,8} {report.Failures.Count,7} {report.CzechUnpaired.Count,12} {report.MissingFromSource,14}"));
        }

        foreach (var (category, report) in _categories)
        {
            foreach (var (reason, names) in report.Skipped.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                builder.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"skipped {category.ToKeyword()} ({reason}): {names.Count}, e.g. {string.Join("; ", names.Take(ExamplesPerReason))}");
            }

            if (report.CzechUnpaired.Count > 0)
            {
                builder.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"unpaired cs {category.ToKeyword()}: {report.CzechUnpaired.Count}, e.g. {string.Join("; ", report.CzechUnpaired.Take(ExamplesPerReason))}");
            }

            foreach (var failure in report.Failures)
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"FAILED {category.ToKeyword()}: {failure}");
            }
        }

        foreach (var warning in Warnings)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"warning: {warning}");
        }

        if (NonSrdReferences.Count > 0)
        {
            builder.AppendLine(
                CultureInfo.InvariantCulture,
                $"warning: SRD text references {NonSrdReferences.Count} non-SRD records (kept as tags in data_json, plain text without a link in descriptions), e.g. {string.Join("; ", NonSrdReferences.Take(ExamplesPerReason))}");
        }

        return builder.ToString();
    }
}

internal sealed class CategoryReport
{
    public int BuiltEnglish { get; set; }

    public int BuiltCzech { get; set; }

    public int Imported { get; set; }

    public int Updated { get; set; }

    public int Unchanged { get; set; }

    public int MissingFromSource { get; set; }

    public Dictionary<string, List<string>> Skipped { get; } = new(StringComparer.Ordinal);

    public List<string> CzechUnpaired { get; } = [];

    public List<string> Failures { get; } = [];
}
