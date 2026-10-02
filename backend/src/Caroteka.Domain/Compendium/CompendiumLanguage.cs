namespace Caroteka.Domain.Compendium;

public static class CompendiumLanguage
{
    public const string Czech = "cs";
    public const string English = "en";

    public static IReadOnlyList<string> All { get; } = [Czech, English];

    public static bool IsSupported(string? language) => language is Czech or English;
}
