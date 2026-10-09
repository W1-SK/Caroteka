using System.Text.Json.Nodes;

namespace Caroteka.Importer.FiveETools;

// A record after _copy/_templates/_versions have been applied. ChainSources holds every source the
// result was built from, so a 2014 record derived from 2024 content can be excluded.
internal sealed record ResolvedRecord(JsonObject Data, IReadOnlySet<string> ChainSources, RecordRef? VersionOf = null);
