using Caroteka.Domain.Characters;

namespace Caroteka.Tests.Unit.Characters;

public class ClassSavingThrowsTests
{
    [Theory]
    [InlineData("Barbarian", "Strength", "Constitution")]
    [InlineData("Bard", "Dexterity", "Charisma")]
    [InlineData("Cleric", "Wisdom", "Charisma")]
    [InlineData("Druid", "Intelligence", "Wisdom")]
    [InlineData("Fighter", "Strength", "Constitution")]
    [InlineData("Monk", "Strength", "Dexterity")]
    [InlineData("Paladin", "Wisdom", "Charisma")]
    [InlineData("Ranger", "Strength", "Dexterity")]
    [InlineData("Rogue", "Dexterity", "Intelligence")]
    [InlineData("Sorcerer", "Constitution", "Charisma")]
    [InlineData("Warlock", "Wisdom", "Charisma")]
    [InlineData("Wizard", "Intelligence", "Wisdom")]
    [InlineData("Barbar", "Strength", "Constitution")]
    [InlineData("Klerik", "Wisdom", "Charisma")]
    [InlineData("Bojovník", "Strength", "Constitution")]
    [InlineData("Mnich", "Strength", "Dexterity")]
    [InlineData("Hraničář", "Strength", "Dexterity")]
    [InlineData("Tulák", "Dexterity", "Intelligence")]
    [InlineData("Zloděj", "Dexterity", "Intelligence")]
    [InlineData("Čaroděj", "Constitution", "Charisma")]
    [InlineData("Černokněžník", "Wisdom", "Charisma")]
    [InlineData("Kouzelník", "Intelligence", "Wisdom")]
    [InlineData("  wIZARD ", "Intelligence", "Wisdom")]
    [InlineData("hranicar", "Strength", "Dexterity")]
    [InlineData("CERNOKNEZNIK", "Wisdom", "Charisma")]
    public void Marks_the_two_class_saves_as_proficient(string className, string first, string second)
    {
        var saves = ClassSavingThrows.CreateFor(className);

        saves.Select(s => s.AbilityName).ShouldBe(ClassSavingThrows.Abilities);
        saves.Where(s => s.IsProficient).Select(s => s.AbilityName).ShouldBe([first, second], ignoreOrder: true);
        saves.ShouldAllBe(s => s.MiscModifier == 0);
    }

    [Theory]
    [InlineData("Artificer")]
    [InlineData("Blood Hunter")]
    [InlineData("")]
    [InlineData(null)]
    public void Unknown_class_gets_all_six_saves_without_proficiency(string? className)
    {
        var saves = ClassSavingThrows.CreateFor(className);

        saves.Select(s => s.AbilityName).ShouldBe(ClassSavingThrows.Abilities);
        saves.ShouldAllBe(s => !s.IsProficient);
    }

    [Fact]
    public void Each_call_returns_independent_entries()
    {
        var first = ClassSavingThrows.CreateFor("Fighter");
        first[0].IsProficient = false;

        ClassSavingThrows.CreateFor("Fighter")[0].IsProficient.ShouldBeTrue();
    }

    [Fact]
    public void Character_create_prefills_class_saves_and_zero_hit_dice_used()
    {
        var character = Character.Create(
            Guid.CreateVersion7(), "Lia", "Rogue", "Halfling", null, null, new AbilityScores(), 8, DateTimeOffset.UnixEpoch);

        character.HitDiceUsed.ShouldBe(0);
        character.SheetData.SavingThrows.Count.ShouldBe(6);
        character.SheetData.SavingThrows.Where(s => s.IsProficient).Select(s => s.AbilityName)
            .ShouldBe(["Dexterity", "Intelligence"], ignoreOrder: true);
    }
}
