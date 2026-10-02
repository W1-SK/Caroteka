namespace Caroteka.Domain.Compendium;

public enum CompendiumCategory
{
    Spell,
    Monster,
    Item,
    Class,
    Race,
    Background,
    Feat,
    Condition,
    Book,
    Adventure,
}

public static class CompendiumCategoryExtensions
{
    // Part of the deterministic id input: renaming a value changes every id in that collection.
    public static string ToKeyword(this CompendiumCategory category) => category switch
    {
        CompendiumCategory.Spell => "spell",
        CompendiumCategory.Monster => "monster",
        CompendiumCategory.Item => "item",
        CompendiumCategory.Class => "class",
        CompendiumCategory.Race => "race",
        CompendiumCategory.Background => "background",
        CompendiumCategory.Feat => "feat",
        CompendiumCategory.Condition => "condition",
        CompendiumCategory.Book => "book",
        CompendiumCategory.Adventure => "adventure",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
    };
}
