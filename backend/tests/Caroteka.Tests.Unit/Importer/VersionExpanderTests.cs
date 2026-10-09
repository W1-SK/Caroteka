using Caroteka.Importer;
using Caroteka.Importer.FiveETools;
using static Caroteka.Tests.Unit.Importer.Json;

namespace Caroteka.Tests.Unit.Importer;

public class VersionExpanderTests
{
    [Fact]
    public void Plain_version_overrides_properties_applies_mod_and_unsets_nulls()
    {
        var versions = Expand("""
            {
              "name": "Wolf", "source": "MM", "srd": true, "cr": "1", "senses": ["keen"], "action": [{ "name": "Bite" }],
              "_versions": [{ "name": "Dire Wolf", "source": "MM", "cr": "2", "senses": null, "_mod": { "action": { "mode": "appendArr", "items": { "name": "Pounce" } } } }]
            }
            """);

        var version = versions.ShouldHaveSingleItem();
        version.Data["name"]!.GetValue<string>().ShouldBe("Dire Wolf");
        version.Data["cr"]!.GetValue<string>().ShouldBe("2");
        version.Data.ContainsKey("senses").ShouldBeFalse();
        version.Data.ContainsKey("srd").ShouldBeFalse();
        version.Data.ContainsKey("_versions").ShouldBeFalse();
        Names(version.Data["action"]).ShouldBe(["Bite", "Pounce"]);
        version.VersionOf.ShouldBe(new RecordRef("Wolf", "MM"));
    }

    [Fact]
    public void Abstract_version_is_implemented_per_variable_set()
    {
        var versions = Expand("""
            {
              "name": "Spirit", "source": "MM", "trait": [{ "name": "Aura", "entries": ["x"] }],
              "_versions": [{
                "_abstract": { "name": "Spirit ({{element}})", "source": "MM", "_mod": { "trait": { "mode": "replaceArr", "replace": "Aura", "items": { "name": "Aura", "entries": ["{{element}} \"aura\""] } } } },
                "_implementations": [{ "_variables": { "element": "Fire", "resist": ["fire"] }, "resist": ["fire"] }, { "_variables": { "element": "Cold" } }]
              }]
            }
            """);

        versions.Select(v => v.Data["name"]!.GetValue<string>()).ShouldBe(["Spirit (Fire)", "Spirit (Cold)"]);
        versions[0].Data["trait"]![0]!["entries"]![0]!.GetValue<string>().ShouldBe("Fire \"aura\"");
        Names(versions[0].Data["resist"]).ShouldBe(["fire"]);
        versions[1].Data.ContainsKey("resist").ShouldBeFalse();
    }

    [Fact]
    public void Unresolved_variable_fails()
    {
        Should.Throw<ImportException>(() => Expand("""
            { "name": "S", "source": "MM", "_versions": [{ "_abstract": { "name": "S ({{x}})", "source": "MM" }, "_implementations": [{ "_variables": { "y": "1" } }] }] }
            """));
    }

    private static List<ResolvedRecord> Expand(string json)
    {
        var data = Object(json);
        return VersionExpander.Expand(new ResolvedRecord(data, new HashSet<string> { "MM" }), "monster").ToList();
    }
}
