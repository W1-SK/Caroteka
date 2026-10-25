namespace Caroteka.Domain.Identity;

public sealed class RefreshToken
{
    public const int TokenHashMaxLength = 64;
    public const int RevokedReasonMaxLength = 200;

    private RefreshToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public User User { get; private set; } = null!;

    public string TokenHash { get; private set; } = null!;

    public Guid FamilyId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset FamilyExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokedReason { get; private set; }

    public Guid? ReplacedById { get; private set; }

    public static RefreshToken Issue(
        Guid userId,
        string tokenHash,
        Guid familyId,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        DateTimeOffset? familyExpiresAt = null)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("Refresh token user id must not be empty.");
        }

        if (familyId == Guid.Empty)
        {
            throw new DomainException("Refresh token family id must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(tokenHash) || tokenHash.Length > TokenHashMaxLength)
        {
            throw new DomainException("Refresh token hash is invalid.");
        }

        if (expiresAt <= createdAt)
        {
            throw new DomainException("Refresh token expiration must be in the future.");
        }

        var hardExpiry = familyExpiresAt ?? expiresAt;
        if (hardExpiry < expiresAt)
        {
            throw new DomainException("Refresh token family expiration cannot precede token expiration.");
        }

        return new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TokenHash = tokenHash,
            FamilyId = familyId,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
            FamilyExpiresAt = hardExpiry,
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
