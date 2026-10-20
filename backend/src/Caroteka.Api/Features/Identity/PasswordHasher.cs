namespace Caroteka.Api.Features.Identity;

public sealed class PasswordHasher
{
    public const int WorkFactor = 12;

    // Pre-hashed once per process so unknown-email and locked-out logins burn the same BCrypt CPU time.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.EnhancedHashPassword("dummy-timing-guard-password", WorkFactor);

    public string Hash(string password) =>
        BCrypt.Net.BCrypt.EnhancedHashPassword(password, WorkFactor);

    public bool Verify(string password, string hash) =>
        BCrypt.Net.BCrypt.EnhancedVerify(password, hash);

    public bool NeedsRehash(string hash) =>
        BCrypt.Net.BCrypt.PasswordNeedsRehash(hash, WorkFactor);

    public void VerifyDummy(string password) =>
        BCrypt.Net.BCrypt.EnhancedVerify(password, DummyHash);
}
