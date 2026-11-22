namespace Caroteka.Domain.Spellbooks;

public sealed class Spellbook
{
    public const int TitleMaxLength = 60;
    public const int MaxSpells = 500;
    public const int MaxSpellbooksPerUser = 50;

    private readonly List<SpellbookSpell> _spells = [];

    private Spellbook()
    {
    }

    public Guid Id { get; private set; }

    public Guid OwnerUserId { get; private set; }

    public Guid? CharacterId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<SpellbookSpell> Spells => _spells;

    public static Spellbook Create(
        Guid ownerUserId,
        string title,
        Guid? characterId,
        IReadOnlyList<Guid> spellIds,
        DateTimeOffset createdAt)
    {
        if (ownerUserId == Guid.Empty)
        {
            throw new DomainException("Spellbook owner user ID must not be empty.");
        }

        var spellbook = new Spellbook
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            CreatedAt = createdAt,
        };

        spellbook.Update(title, characterId, spellIds, createdAt);
        return spellbook;
    }

    public void Update(string title, Guid? characterId, IReadOnlyList<Guid> spellIds, DateTimeOffset updatedAt)
    {
        if (characterId == Guid.Empty)
        {
            throw new DomainException("Character ID must not be empty.");
        }

        var validTitle = ValidateTitle(title);
        ValidateSpellIds(spellIds);

        Title = validTitle;
        CharacterId = characterId;
        ReplaceSpells(spellIds);
        UpdatedAt = updatedAt;
    }

    private static void ValidateSpellIds(IReadOnlyList<Guid> spellIds)
    {
        ArgumentNullException.ThrowIfNull(spellIds);

        if (spellIds.Count > MaxSpells)
        {
            throw new DomainException($"A spellbook can contain at most {MaxSpells} spells.");
        }

        var wanted = new HashSet<Guid>();
        foreach (var spellId in spellIds)
        {
            if (spellId == Guid.Empty)
            {
                throw new DomainException("Spell ID must not be empty.");
            }

            if (!wanted.Add(spellId))
            {
                throw new DomainException("A spellbook cannot contain the same spell twice.");
            }
        }
    }

    // Entries that stay in the book are moved rather than recreated, so a reorder is an update of positions
    // and never a delete and insert of the same (spellbook_id, spell_id) key.
    private void ReplaceSpells(IReadOnlyList<Guid> spellIds)
    {
        var wanted = spellIds.ToHashSet();
        var existing = _spells.ToDictionary(entry => entry.SpellId);
        _spells.RemoveAll(entry => !wanted.Contains(entry.SpellId));

        for (var position = 0; position < spellIds.Count; position++)
        {
            if (existing.TryGetValue(spellIds[position], out var entry))
            {
                entry.MoveTo(position);
            }
            else
            {
                _spells.Add(new SpellbookSpell(Id, spellIds[position], position));
            }
        }

        _spells.Sort((left, right) => left.Position.CompareTo(right.Position));
    }

    private static string ValidateTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Spellbook title must not be empty.");
        }

        var trimmed = title.Trim();
        if (trimmed.Length > TitleMaxLength)
        {
            throw new DomainException($"Spellbook title must be at most {TitleMaxLength} characters long.");
        }

        return trimmed;
    }
}
