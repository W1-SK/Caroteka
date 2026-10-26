namespace Caroteka.Domain.Characters;

public sealed class DeathSaves
{
    public const int RequiredCount = 3;

    public int Successes { get; private set; }

    public int Failures { get; private set; }

    public bool IsDead => Failures >= RequiredCount;

    public void RecordSuccess()
    {
        Successes = Math.Min(RequiredCount, Successes + 1);
        if (Successes >= RequiredCount)
        {
            Reset();
        }
    }

    public void RecordFailure() => Failures = Math.Min(RequiredCount, Failures + 1);

    public void Set(int successes, int failures)
    {
        if (successes is < 0 or > RequiredCount)
        {
            throw new DomainException($"Death save successes must be between 0 and {RequiredCount}.");
        }

        if (failures is < 0 or > RequiredCount)
        {
            throw new DomainException($"Death save failures must be between 0 and {RequiredCount}.");
        }

        Successes = successes;
        Failures = failures;
    }

    public void Reset()
    {
        Successes = 0;
        Failures = 0;
    }
}
