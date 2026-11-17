using Caroteka.Importer.Descriptions;

namespace Caroteka.Tests.Unit.Importer;

public class RenderDescriptionsOptionsTests
{
    [Fact]
    public void Parses_dry_run_and_connection()
    {
        RenderDescriptionsOptions.Parse(["--dry-run", "--connection", "Host=db"])
            .ShouldBe(new RenderDescriptionsOptions(DryRun: true, ConnectionString: "Host=db"));
        RenderDescriptionsOptions.Parse([]).ShouldBe(new RenderDescriptionsOptions(DryRun: false, ConnectionString: null));
    }

    [Theory]
    [InlineData("--connection")]
    [InlineData("--connection", "--dry-run")]
    [InlineData("--scope", "srd")]
    public void Rejects_invalid_arguments(params string[] args)
    {
        Should.Throw<ArgumentException>(() => RenderDescriptionsOptions.Parse(args));
    }
}
