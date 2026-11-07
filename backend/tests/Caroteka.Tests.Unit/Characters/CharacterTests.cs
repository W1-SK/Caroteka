using Caroteka.Domain;
using Caroteka.Domain.Characters;

namespace Caroteka.Tests.Unit.Characters;

public class CharacterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1, -5)]
    [InlineData(9, -1)]
    [InlineData(10, 0)]
    [InlineData(11, 0)]
    [InlineData(15, 2)]
    [InlineData(20, 5)]
    [InlineData(30, 10)]
    public void AbilityScores_computes_standard_5e_modifier(int score, int expectedModifier)
    {
        AbilityScores.GetModifier(score).ShouldBe(expectedModifier);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void AbilityScores_rejects_out_of_range_scores(int invalidScore)
    {
        Should.Throw<DomainException>(() => new AbilityScores(invalidScore, 10, 10, 10, 10, 10));
    }

    [Fact]
    public void Create_initializes_defaults_and_derived_initiative()
    {
        var ownerId = Guid.CreateVersion7();
        var character = Character.Create(
            ownerId,
            "  Aldric  ",
            "Fighter",
            "Human",
            "Soldier",
            "Lawful Good",
            new AbilityScores(16, 14, 15, 10, 12, 8),
            12,
            Now,
            subclass: "Champion",
            subraceName: "Variant Human");

        character.Id.Version.ShouldBe(7);
        character.OwnerUserId.ShouldBe(ownerId);
        character.Name.ShouldBe("Aldric");
        character.Subclass.ShouldBe("Champion");
        character.SubraceName.ShouldBe("Variant Human");
        character.Level.ShouldBe(1);
        character.ProficiencyBonus.ShouldBe(2);
        character.CurrentHitPoints.ShouldBe(12);
        character.MaxHitPoints.ShouldBe(12);
        character.Initiative.ShouldBe(2);
        character.IsPublic.ShouldBeFalse();
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(8, 3)]
    [InlineData(9, 4)]
    [InlineData(13, 5)]
    [InlineData(17, 6)]
    [InlineData(20, 6)]
    public void ProficiencyBonus_scales_by_character_level(int targetLevel, int expectedBonus)
    {
        var character = CreateSampleCharacter();
        for (var i = 1; i < targetLevel; i++)
        {
            character.LevelUp(5, Now.AddMinutes(i));
        }

        character.Level.ShouldBe(targetLevel);
        character.ProficiencyBonus.ShouldBe(expectedBonus);
    }

    [Fact]
    public void LevelUp_caps_at_level_20()
    {
        var character = CreateSampleCharacter();
        for (var i = 1; i < 20; i++)
        {
            character.LevelUp(4, Now.AddMinutes(i));
        }

        Should.Throw<DomainException>(() => character.LevelUp(4, Now.AddHours(1)));
    }

    [Fact]
    public void HitDiceUsed_starts_at_zero_and_is_bounded_by_level()
    {
        var character = CreateSampleCharacter();
        character.HitDiceUsed.ShouldBe(0);

        character.SetHitDiceUsed(1, Now.AddMinutes(1));
        character.HitDiceUsed.ShouldBe(1);

        Should.Throw<DomainException>(() => character.SetHitDiceUsed(2, Now.AddMinutes(2)));
        Should.Throw<DomainException>(() => character.SetHitDiceUsed(-1, Now.AddMinutes(2)));
        character.HitDiceUsed.ShouldBe(1);

        character.LevelUp(6, Now.AddMinutes(3));
        character.HitDiceUsed.ShouldBe(1);
        character.SetHitDiceUsed(2, Now.AddMinutes(4));
        character.HitDiceUsed.ShouldBe(2);
    }

    [Fact]
    public void UpdateMechanics_keeps_hit_dice_used_when_null_and_validates_without_partial_changes()
    {
        var character = CreateSampleCharacter();
        character.LevelUp(6, Now.AddMinutes(1));
        character.UpdateMechanics(300, 14, 2, 30, "2d6", 2, Now.AddMinutes(2));
        character.HitDiceUsed.ShouldBe(2);

        character.UpdateMechanics(400, 15, 2, 30, "2d6", null, Now.AddMinutes(3));
        character.HitDiceUsed.ShouldBe(2);
        character.ExperiencePoints.ShouldBe(400);

        Should.Throw<DomainException>(() => character.UpdateMechanics(900, 18, 2, 30, "2d6", 3, Now.AddMinutes(4)));
        character.ExperiencePoints.ShouldBe(400);
        character.ArmorClass.ShouldBe(15);
        character.HitDiceUsed.ShouldBe(2);
    }

    [Fact]
    public void SetAbilityScores_replaces_all_scores_or_none()
    {
        var character = CreateSampleCharacter();

        character.SetAbilityScores(16, 14, 13, 12, 10, 8, Now.AddMinutes(1));
        character.AbilityScores.Strength.ShouldBe(16);
        character.AbilityScores.Charisma.ShouldBe(8);
        character.UpdatedAt.ShouldBe(Now.AddMinutes(1));

        Should.Throw<DomainException>(() => character.SetAbilityScores(20, 20, 20, 20, 20, 31, Now.AddMinutes(2)));
        character.AbilityScores.Strength.ShouldBe(16);
        character.AbilityScores.Charisma.ShouldBe(8);
        character.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void ApplyDamage_absorbs_temporary_hp_before_current_hp_and_resets_death_saves_at_zero()
    {
        var character = CreateSampleCharacter(maxHp: 10);
        character.UpdateHitPoints(5, 4, 2, 1, Now.AddMinutes(1));

        character.ApplyDamage(6, Now.AddMinutes(2));

        character.TemporaryHitPoints.ShouldBe(0);
        character.CurrentHitPoints.ShouldBe(3);
        character.DeathSaves.Successes.ShouldBe(2);

        character.ApplyDamage(10, Now.AddMinutes(3));

        character.CurrentHitPoints.ShouldBe(0);
        character.DeathSaves.Successes.ShouldBe(0);
        character.DeathSaves.Failures.ShouldBe(0);
    }

    [Fact]
    public void Heal_clamps_to_max_hp_and_clears_death_saves_when_reviving_from_zero()
    {
        var character = CreateSampleCharacter(maxHp: 10);
        character.UpdateHitPoints(0, 0, 1, 2, Now.AddMinutes(1));

        character.Heal(15, Now.AddMinutes(2));

        character.CurrentHitPoints.ShouldBe(10);
        character.DeathSaves.Successes.ShouldBe(0);
        character.DeathSaves.Failures.ShouldBe(0);
    }

    [Fact]
    public void AssignToCampaign_rejects_moving_directly_between_two_campaigns()
    {
        var character = CreateSampleCharacter();
        var firstCampaign = Guid.CreateVersion7();
        var secondCampaign = Guid.CreateVersion7();

        character.AssignToCampaign(firstCampaign, Now.AddMinutes(1));
        Should.Throw<DomainException>(() => character.AssignToCampaign(secondCampaign, Now.AddMinutes(2)));

        character.RemoveFromCampaign(Now.AddMinutes(3));
        character.CampaignId.ShouldBeNull();
        character.AssignToCampaign(secondCampaign, Now.AddMinutes(4));
        character.CampaignId.ShouldBe(secondCampaign);
    }

    [Fact]
    public void Inventory_and_spellbook_helpers_compute_expected_values()
    {
        var inventory = new InventoryData
        {
            CarryingCapacityMultiplier = 2.0m,
            Items =
            [
                new InventoryItem { Name = "Chain Mail", Quantity = 1, Weight = 55m },
                new InventoryItem { Name = "Rations", Quantity = 5, Weight = 2m },
            ],
        };

        inventory.GetCarryingCapacity(16).ShouldBe(480m);
        inventory.GetTotalCarriedWeight().ShouldBe(65m);

        var spellbook = new SpellbookData
        {
            SpellSaveDcMiscModifier = 1,
            SpellAttackBonusMiscModifier = 1,
            SpellSlots = [new SpellSlotLevel { Level = 1, MaxSlots = 2, UsedSlots = 1 }],
        };

        spellbook.GetSpellSaveDc(proficiencyBonus: 2, spellcastingAbilityModifier: 3).ShouldBe(14);
        spellbook.GetSpellAttackBonus(proficiencyBonus: 2, spellcastingAbilityModifier: 3).ShouldBe(6);
        spellbook.HasAvailableSlot(1).ShouldBeTrue();
        spellbook.HasAvailableSlot(2).ShouldBeFalse();
        spellbook.StartConcentration("Bless", Now);
        spellbook.Concentration!.SpellName.ShouldBe("Bless");
        spellbook.BreakConcentration();
        spellbook.Concentration.ShouldBeNull();
    }

    private static Character CreateSampleCharacter(int maxHp = 10) =>
        Character.Create(
            Guid.CreateVersion7(),
            "Lyra",
            "Wizard",
            "Elf",
            "Sage",
            "Neutral Good",
            new AbilityScores(),
            maxHp,
            Now);
}
