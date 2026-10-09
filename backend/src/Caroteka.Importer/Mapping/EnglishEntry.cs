namespace Caroteka.Importer.Mapping;

// An English record ready for import plus the names a Czech translation may refer to it by:
// the 5e.tools name and, for renamed SRD content, the SRD name.
internal sealed record EnglishEntry(ICompendiumRow Row, string Kind, string FiveEToolsName, string? SrdName, bool IsVersion);
