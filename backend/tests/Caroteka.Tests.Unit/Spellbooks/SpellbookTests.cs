using Caroteka.Domain;
using Caroteka.Domain.Spellbooks;

namespace Caroteka.Tests.Unit.Spellbooks;

public class SpellbookTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_trims_title_and_keeps_spell_order()
    {
        var ownerId = Guid.CreateVersion7();
        var characterId = Guid.CreateVersion7();
        Guid[] spellIds = [Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()];

        var spellbook = Spellbook.Create(ownerId, "  Léčení a ochrana  ", characterId, spellIds, Now);

        spellbook.Id.Version.ShouldBe(7);
        spellbook.OwnerUserId.ShouldBe(ownerId);
        spellbook.CharacterId.ShouldBe(characterId);
        spellbook.Title.ShouldBe("Léčení a ochrana");
        spellbook.CreatedAt.ShouldBe(Now);
        spellbook.UpdatedAt.ShouldBe(Now);
        spellbook.Spells.Select(entry => entry.SpellId).ShouldBe(spellIds);
        spellbook.Spells.Select(entry => entry.Position).ShouldBe([0, 1, 2]);
        spellbook.Spells.ShouldAllBe(entry => entry.SpellbookId == spellbook.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_rejects_blank_title(string? title) =>
        Should.Throw<DomainException>(() => Spellbook.Create(Guid.CreateVersion7(), title!, null, [], Now));

    [Fact]
    public void Title_length_is_checked_after_trimming()
    {
        var atLimit = new string('a', Spellbook.TitleMaxLength);

        Spellbook.Create(Guid.CreateVersion7(), $"  {atLimit}  ", null, [], Now).Title.ShouldBe(atLimit);
        Should.Throw<DomainException>(() => Spellbook.Create(Guid.CreateVersion7(), atLimit + "a", null, [], Now));
    }

    [Fact]
    public void Create_rejects_empty_owner_and_empty_character_id()
    {
        Should.Throw<DomainException>(() => Spellbook.Create(Guid.Empty, "Kniha", null, [], Now));
        Should.Throw<DomainException>(() => Spellbook.Create(Guid.CreateVersion7(), "Kniha", Guid.Empty, [], Now));
    }

    [Fact]
    public void Spell_list_rejects_duplicates_empty_ids_and_more_than_the_cap()
    {
        var ownerId = Guid.CreateVersion7();
        var spellId = Guid.CreateVersion7();

        Should.Throw<DomainException>(() => Spellbook.Create(ownerId, "Kniha", null, [spellId, spellId], Now));
        Should.Throw<DomainException>(() => Spellbook.Create(ownerId, "Kniha", null, [Guid.Empty], Now));

        var atCap = Enumerable.Range(0, Spellbook.MaxSpells).Select(_ => Guid.CreateVersion7()).ToList();
        Spellbook.Create(ownerId, "Kniha", null, atCap, Now).Spells.Count.ShouldBe(Spellbook.MaxSpells);
        Should.Throw<DomainException>(() => Spellbook.Create(ownerId, "Kniha", null, [.. atCap, Guid.CreateVersion7()], Now));
    }

    [Fact]
    public void Update_replaces_title_character_and_spells_and_moves_kept_entries()
    {
        Guid a = Guid.CreateVersion7(), b = Guid.CreateVersion7(), c = Guid.CreateVersion7(), d = Guid.CreateVersion7();
        var spellbook = Spellbook.Create(Guid.CreateVersion7(), "Kniha", Guid.CreateVersion7(), [a, b, c], Now);
        var keptEntry = spellbook.Spells.Single(entry => entry.SpellId == c);

        spellbook.Update("Nová kniha", null, [c, d, a], Now.AddMinutes(5));

        spellbook.Title.ShouldBe("Nová kniha");
        spellbook.CharacterId.ShouldBeNull();
        spellbook.CreatedAt.ShouldBe(Now);
        spellbook.UpdatedAt.ShouldBe(Now.AddMinutes(5));
        spellbook.Spells.Select(entry => entry.SpellId).ShouldBe([c, d, a]);
        spellbook.Spells.Select(entry => entry.Position).ShouldBe([0, 1, 2]);
        spellbook.Spells[0].ShouldBeSameAs(keptEntry);
    }

    [Fact]
    public void Failed_update_leaves_the_spellbook_unchanged()
    {
        var spellId = Guid.CreateVersion7();
        var spellbook = Spellbook.Create(Guid.CreateVersion7(), "Kniha", null, [spellId], Now);

        Should.Throw<DomainException>(() => spellbook.Update("Jiná", null, [Guid.CreateVersion7(), Guid.Empty], Now.AddMinutes(1)));
        Should.Throw<DomainException>(() => spellbook.Update(" ", null, [], Now.AddMinutes(1)));

        spellbook.Title.ShouldBe("Kniha");
        spellbook.Spells.Select(entry => entry.SpellId).ShouldBe([spellId]);
        spellbook.UpdatedAt.ShouldBe(Now);
    }
}
