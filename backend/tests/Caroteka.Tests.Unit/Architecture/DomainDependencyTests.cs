using System.Text.Json;
using Caroteka.Domain;

namespace Caroteka.Tests.Unit.Architecture;

public class DomainDependencyTests
{
    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("Npgsql")]
    public void Domain_assembly_does_not_reference_infrastructure(string forbiddenPrefix)
    {
        var referenced = typeof(DomainException).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty);

        referenced.ShouldNotContain(name => name.StartsWith(forbiddenPrefix, StringComparison.Ordinal));
    }

    // The IL check misses references that are declared but never used in code.
    // The restore output is checked instead of the .csproj so that dependencies coming
    // from Directory.*.props, GlobalPackageReference or the Web SDK are caught too.
    [Fact]
    public void Domain_project_restores_no_dependencies()
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(FindDomainAssetsFile()));
        var root = assets.RootElement;

        root.GetProperty("libraries").EnumerateObject().Select(p => p.Name).ShouldBeEmpty();

        var frameworks = root.GetProperty("project").GetProperty("frameworks")
            .EnumerateObject()
            .SelectMany(tfm => tfm.Value.TryGetProperty("frameworkReferences", out var refs)
                ? refs.EnumerateObject().Select(r => r.Name)
                : []);

        frameworks.ShouldAllBe(name => name == "Microsoft.NETCore.App");
    }

    private static string FindDomainAssetsFile()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Caroteka.Domain", "obj", "project.assets.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("Caroteka.Domain restore output not found above " + AppContext.BaseDirectory);
    }
}
