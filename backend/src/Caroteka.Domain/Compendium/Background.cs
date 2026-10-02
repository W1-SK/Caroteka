namespace Caroteka.Domain.Compendium;

public sealed class Background : CompendiumEntry
{
    private Background()
    {
    }

    public Background(
        CompendiumEntryHeader header,
        string? skillProficiencies = null,
        string? toolProficiencies = null,
        string? languages = null)
        : base(CompendiumCategory.Background, header)
    {
        SkillProficiencies = Optional(skillProficiencies, nameof(SkillProficiencies));
        ToolProficiencies = Optional(toolProficiencies, nameof(ToolProficiencies));
        Languages = Optional(languages, nameof(Languages));
    }

    public string? SkillProficiencies { get; private set; }

    public string? ToolProficiencies { get; private set; }

    public string? Languages { get; private set; }
}
