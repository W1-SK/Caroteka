namespace Caroteka.Domain.Spellbooks;

public sealed class SpellbookSpell
{
    private SpellbookSpell()
    {
    }

    internal SpellbookSpell(Guid spellbookId, Guid spellId, int position)
    {
        SpellbookId = spellbookId;
        SpellId = spellId;
        Position = position;
    }

    public Guid SpellbookId { get; private set; }

    public Guid SpellId { get; private set; }

    public int Position { get; private set; }

    internal void MoveTo(int position) => Position = position;
}
