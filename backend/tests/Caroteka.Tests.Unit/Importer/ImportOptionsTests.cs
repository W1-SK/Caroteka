using Caroteka.Importer;

namespace Caroteka.Tests.Unit.Importer;

public class ImportOptionsTests
{
    [Fact]
    public void Parses_full_scope()
    {
        var options = ImportOptions.Parse(["--scope", "full", "--data-5etools", "/d", "--data-cs", "/cs", "--dry-run"]);

        options.ShouldBe(new ImportOptions(ImportScope.Full, "/d", "/cs", null, DryRun: true, ConnectionString: null));
    }

    [Theory]
    [InlineData("--data-5etools", "/d")]
    [InlineData("--scope", "full")]
    [InlineData("--scope", "everything", "--data-5etools", "/d")]
    [InlineData("--scope", "srd", "--data-5etools", "/d", "--data-cs", "/cs")]
    [InlineData("--scope", "full", "--data-5etools", "/d", "--cs-srd-path", "/cs")]
    [InlineData("--scope", "full", "--data-5etools")]
    [InlineData("--scope", "full", "--data-5etools", "/d", "--force")]
    public void Rejects_invalid_arguments(params string[] args)
    {
        Should.Throw<ArgumentException>(() => ImportOptions.Parse(args));
    }
}
