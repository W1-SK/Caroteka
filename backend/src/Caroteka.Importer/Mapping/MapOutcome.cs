namespace Caroteka.Importer.Mapping;

// An expected, documented reason not to import a record (it is reported, never silently dropped).
internal sealed record MapOutcome(ICompendiumRow? Row, string? SkipReason)
{
    public static MapOutcome Of(ICompendiumRow row) => new(row, null);

    public static MapOutcome Skip(string reason) => new(null, reason);
}
