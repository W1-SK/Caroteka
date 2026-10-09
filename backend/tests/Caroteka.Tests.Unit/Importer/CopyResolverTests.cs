using Caroteka.Importer;
using Caroteka.Importer.FiveETools;
using static Caroteka.Tests.Unit.Importer.Json;

namespace Caroteka.Tests.Unit.Importer;

public class CopyResolverTests
{
    [Fact]
    public void Resolves_multi_level_chain_with_own_properties_winning()
    {
        var resolver = Resolver(
            ("monster", """{ "name": "Base", "source": "MM", "page": 3, "srd": true, "size": ["M"], "cr": "1", "trait": [{ "name": "A" }] }"""),
            ("monster", """{ "name": "Middle", "source": "TST", "_copy": { "name": "Base", "source": "MM", "_mod": { "trait": { "mode": "appendArr", "items": { "name": "B" } } } }, "cr": "2" }"""));

        var top = resolver.Resolve("monster", Object("""
            { "name": "Top", "source": "OTH", "_copy": { "name": "middle", "source": "tst", "_mod": { "trait": { "mode": "appendArr", "items": { "name": "C" } } } } }
            """));

        top.Data["name"]!.GetValue<string>().ShouldBe("Top");
        top.Data["cr"]!.GetValue<string>().ShouldBe("2");
        Names(top.Data["trait"]).ShouldBe(["A", "B", "C"]);
        top.Data.ContainsKey("_copy").ShouldBeFalse();
        top.ChainSources.ShouldBe(["OTH", "TST", "MM"], ignoreOrder: true);
    }

    [Fact]
    public void Licence_and_page_metadata_is_not_inherited_unless_preserved()
    {
        var resolver = Resolver(("monster", """{ "name": "Base", "source": "MM", "page": 3, "srd": true, "hasFluff": true }"""));

        var plain = resolver.Resolve("monster", Object("""{ "name": "A", "source": "TST", "_copy": { "name": "Base", "source": "MM" } }"""));
        var preserved = resolver.Resolve("monster", Object("""{ "name": "B", "source": "TST", "_copy": { "name": "Base", "source": "MM", "_preserve": { "page": true } } }"""));

        plain.Data.ContainsKey("srd").ShouldBeFalse();
        plain.Data.ContainsKey("page").ShouldBeFalse();
        plain.Data.ContainsKey("hasFluff").ShouldBeFalse();
        preserved.Data["page"]!.GetValue<int>().ShouldBe(3);
        preserved.Data.ContainsKey("srd").ShouldBeFalse();
    }

    [Fact]
    public void Applies_templates_including_copied_templates()
    {
        var resolver = Resolver(
            ("monster", """{ "name": "Base", "source": "MM", "type": "humanoid", "cr": "1", "wis": 10 }"""),
            (CopyResolver.TemplateKind, """{ "name": "T1", "source": "DMG", "apply": { "_root": { "type": "fey" }, "_mod": { "resist": { "mode": "appendIfNotExistsArr", "items": "fire" } } } }"""),
            (CopyResolver.TemplateKind, """{ "name": "T2", "source": "DMG", "_copy": { "name": "T1", "source": "DMG", "_mod": { "_": { "mode": "setProp", "prop": "apply._root.type", "value": "undead" } } } }"""));

        var result = resolver.Resolve("monster", Object("""
            { "name": "X", "source": "TST", "_copy": { "name": "Base", "source": "MM", "_templates": [{ "name": "T2", "source": "DMG" }] } }
            """));

        result.Data["type"]!.GetValue<string>().ShouldBe("undead");
        Names(result.Data["resist"]).ShouldBe(["fire"]);
        result.ChainSources.ShouldContain("DMG");
    }

    [Fact]
    public void Detects_cycles()
    {
        var resolver = Resolver(
            ("monster", """{ "name": "A", "source": "TST", "_copy": { "name": "B", "source": "TST" } }"""),
            ("monster", """{ "name": "B", "source": "TST", "_copy": { "name": "A", "source": "TST" } }"""));

        Should.Throw<ImportException>(() => resolver.Resolve("monster", Object("""{ "name": "A", "source": "TST", "_copy": { "name": "B", "source": "TST" } }""")))
            .Message.ShouldContain("cycle");
    }

    [Fact]
    public void Missing_base_fails()
    {
        var resolver = Resolver(("monster", """{ "name": "A", "source": "TST" }"""));

        Should.Throw<ImportException>(() => resolver.Resolve("monster", Object("""{ "name": "X", "source": "TST", "_copy": { "name": "Nope", "source": "MM" } }""")));
    }

    [Fact]
    public void Resolved_records_are_independent_copies()
    {
        var resolver = Resolver(("monster", """{ "name": "Base", "source": "MM", "trait": [] }"""));
        var raw = Object("""{ "name": "X", "source": "TST", "_copy": { "name": "Base", "source": "MM" } }""");

        resolver.Resolve("monster", raw).Data["trait"]!.AsArray().Add("mutated");

        resolver.Resolve("monster", raw).Data["trait"]!.AsArray().Count.ShouldBe(0);
    }

    private static CopyResolver Resolver(params (string Kind, string Json)[] records)
    {
        var pools = new Dictionary<string, RecordPool>();
        foreach (var (kind, json) in records)
        {
            if (!pools.TryGetValue(kind, out var pool))
            {
                pools[kind] = pool = new RecordPool(kind);
            }

            pool.Add(Object(json));
        }

        return new CopyResolver(pools);
    }
}
