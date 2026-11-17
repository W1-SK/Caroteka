using System.Globalization;
using System.Text;
using Caroteka.Domain.Compendium;
using static System.FormattableString;

namespace Caroteka.Importer.Descriptions;

internal sealed class DescriptionReport
{
    private const int Examples = 5;

    private readonly Dictionary<CompendiumCategory, DescriptionCounts> _categories =
        Enum.GetValues<CompendiumCategory>().ToDictionary(category => category, _ => new DescriptionCounts());

    public SortedSet<string> NonSrdReferences { get; } = new(StringComparer.Ordinal);

    public bool HasFailures => _categories.Values.Any(counts => counts.Failures.Count > 0);

    public DescriptionCounts this[CompendiumCategory category] => _categories[category];

    public void AddNonSrdReference(string reference) => NonSrdReferences.Add(reference);

    public string Render(bool dryRun)
    {
        var builder = new StringBuilder();
        builder.AppendLine(dryRun ? "Dry run: nothing was written." : HasFailures ? "Rendering failed; nothing was written." : "Descriptions rendered.");
        builder.AppendLine();
        builder.AppendLine(Invariant($"{"category",-11} {(dryRun ? "would update" : "updated"),12} {"unchanged",10} {"failed",7}"));

        foreach (var (category, counts) in _categories)
        {
            builder.AppendLine(Invariant($"{category.ToKeyword(),-11} {counts.Updated,12} {counts.Unchanged,10} {counts.Failures.Count,7}"));
        }

        foreach (var (category, counts) in _categories)
        {
            foreach (var failure in counts.Failures)
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"FAILED {category.ToKeyword()}: {failure}");
            }
        }

        if (NonSrdReferences.Count > 0)
        {
            builder.AppendLine(
                CultureInfo.InvariantCulture,
                $"warning: SRD text references {NonSrdReferences.Count} records that are missing or not SRD (plain text without a link), e.g. {string.Join("; ", NonSrdReferences.Take(Examples))}");
        }

        return builder.ToString();
    }
}

internal sealed class DescriptionCounts
{
    public int Updated { get; set; }

    public int Unchanged { get; set; }

    public List<string> Failures { get; } = [];
}
