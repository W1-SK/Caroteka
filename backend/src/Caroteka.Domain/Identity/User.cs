using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Caroteka.Domain.Identity;

public sealed partial class User
{
    public const int EmailMaxLength = 256;
    public const int UserNameMinLength = 3;
    public const int UserNameMaxLength = 32;
    public const int AvatarUrlMaxLength = 512;
    public const int MaxFailedLoginAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly List<UserRole> _roles = [];

    private User()
    {
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; } = null!;

    public string NormalizedEmail { get; private set; } = null!;

    public string UserName { get; private set; } = null!;

    public string NormalizedUserName { get; private set; } = null!;

    public string PasswordHash { get; private set; } = null!;

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutEnd { get; private set; }

    public string? AvatarUrl { get; private set; }

    // Embedded in access tokens; any change invalidates every token issued before it.
    public Guid SecurityStamp { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<UserRole> Roles => _roles;

    public static User Create(
        string email,
        string userName,
        string passwordHash,
        DateTimeOffset createdAt,
        string? avatarUrl = null)
    {
        var normalizedEmail = ValidateEmail(email, out var trimmedEmail);
        var normalizedUserName = ValidateUserName(userName, out var trimmedUserName);

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("Password hash must not be empty.");
        }

        string? normalizedAvatar = null;
        if (!string.IsNullOrWhiteSpace(avatarUrl))
        {
            normalizedAvatar = avatarUrl.Trim();
            if (normalizedAvatar.Length > AvatarUrlMaxLength)
            {
                throw new DomainException($"Avatar URL must be at most {AvatarUrlMaxLength} characters long.");
            }
        }

        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Email = trimmedEmail,
            NormalizedEmail = normalizedEmail,
            UserName = trimmedUserName,
            NormalizedUserName = normalizedUserName,
            PasswordHash = passwordHash,
            AvatarUrl = normalizedAvatar,
            SecurityStamp = Guid.NewGuid(),
            CreatedAt = createdAt,
        };

        user._roles.Add(new UserRole(user.Id, AppRole.Player));
        return user;
    }

    public bool IsLockedOut(DateTimeOffset now) => LockoutEnd is { } until && until > now;

    public void RegisterFailedLogin(DateTimeOffset now, int maxAttempts = MaxFailedLoginAttempts, TimeSpan? lockoutDuration = null)
    {
        if (LockoutEnd is not null && LockoutEnd <= now)
        {
            FailedLoginCount = 0;
            LockoutEnd = null;
        }

        FailedLoginCount++;
        if (FailedLoginCount >= maxAttempts)
        {
            LockoutEnd = now + (lockoutDuration ?? LockoutDuration);
        }
    }

    public void ResetLockout()
    {
        FailedLoginCount = 0;
        LockoutEnd = null;
    }

    public void GrantRole(AppRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new DomainException($"Role '{role}' is not supported.");
        }

        if (_roles.Any(existing => existing.Role == role))
        {
            return;
        }

        _roles.Add(new UserRole(Id, role));
    }

    public void RevokeRole(AppRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new DomainException($"Role '{role}' is not supported.");
        }

        if (role == AppRole.Player)
        {
            throw new DomainException("The Player role cannot be removed.");
        }

        var existing = _roles.FirstOrDefault(r => r.Role == role);
        if (existing is not null)
        {
            _roles.Remove(existing);
            RotateSecurityStamp();
        }
    }

    public void ChangePassword(string newPasswordHash)
    {
        SetPasswordHash(newPasswordHash);
        RotateSecurityStamp();
    }

    // Re-hashing the same password with newer parameters is not a credential change,
    // so it must not sign the user out of other sessions.
    public void UpgradePasswordHash(string rehashedPassword) => SetPasswordHash(rehashedPassword);

    private void RotateSecurityStamp() => SecurityStamp = Guid.NewGuid();

    public void ChangeEmail(string newEmail)
    {
        var normalized = ValidateEmail(newEmail, out var trimmed);
        if (string.Equals(NormalizedEmail, normalized, StringComparison.Ordinal))
        {
            throw new DomainException("New email must differ from the current email.");
        }

        Email = trimmed;
        NormalizedEmail = normalized;
        RotateSecurityStamp();
    }

    public void UpdateProfile(string userName)
    {
        var normalized = ValidateUserName(userName, out var trimmed);
        UserName = trimmed;
        NormalizedUserName = normalized;
    }

    private void SetPasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("Password hash must not be empty.");
        }

        PasswordHash = passwordHash;
    }

    private static string ValidateEmail(string? email, out string trimmed)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException("Email must not be empty.");
        }

        trimmed = email.Trim();
        if (trimmed.Length > EmailMaxLength)
        {
            throw new DomainException($"Email must be at most {EmailMaxLength} characters long.");
        }

        if (!MailAddress.TryCreate(trimmed, out var parsed) || !string.Equals(parsed.Address, trimmed, StringComparison.Ordinal))
        {
            throw new DomainException("Email format is not valid.");
        }

        return trimmed.ToLowerInvariant();
    }

    private static string ValidateUserName(string? userName, out string trimmed)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new DomainException("Username must not be empty.");
        }

        trimmed = userName.Trim();
        if (trimmed.Length < UserNameMinLength || trimmed.Length > UserNameMaxLength)
        {
            throw new DomainException($"Username must be between {UserNameMinLength} and {UserNameMaxLength} characters long.");
        }

        if (!UserNamePattern().IsMatch(trimmed))
        {
            throw new DomainException("Username may contain only letters, digits, '.', '_' and '-'.");
        }

        return trimmed.ToLowerInvariant();
    }

    [GeneratedRegex("^[a-zA-Z0-9_.-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex UserNamePattern();
}
