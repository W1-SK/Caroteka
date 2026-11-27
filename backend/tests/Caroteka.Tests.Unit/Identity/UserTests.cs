using Caroteka.Domain;
using Caroteka.Domain.Identity;

namespace Caroteka.Tests.Unit.Identity;

public class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_assigns_player_role_and_normalizes_identifiers()
    {
        var user = User.Create("  Gandalf@Example.COM ", "  Gandalf_Grey ", "hash-value", Now);

        user.Id.Version.ShouldBe(7);
        user.Email.ShouldBe("Gandalf@Example.COM");
        user.NormalizedEmail.ShouldBe("gandalf@example.com");
        user.UserName.ShouldBe("Gandalf_Grey");
        user.NormalizedUserName.ShouldBe("gandalf_grey");
        user.Roles.Select(r => r.Role).ShouldBe([AppRole.Player]);
    }

    [Fact]
    public void RegisterFailedLogin_locks_account_on_fifth_attempt_for_15_minutes()
    {
        var user = User.Create("frodo@shire.test", "Frodo", "hash", Now);

        for (var i = 0; i < 4; i++)
        {
            user.RegisterFailedLogin(Now.AddSeconds(i));
            user.IsLockedOut(Now.AddSeconds(i)).ShouldBeFalse();
        }

        user.RegisterFailedLogin(Now.AddSeconds(4));

        user.FailedLoginCount.ShouldBe(5);
        user.IsLockedOut(Now.AddMinutes(14)).ShouldBeTrue();
        user.IsLockedOut(Now.AddMinutes(16)).ShouldBeFalse();
    }

    [Fact]
    public void ResetLockout_clears_failed_count_and_lockout_end()
    {
        var user = User.Create("frodo@shire.test", "Frodo", "hash", Now);
        for (var i = 0; i < 5; i++)
        {
            user.RegisterFailedLogin(Now);
        }

        user.ResetLockout();

        user.FailedLoginCount.ShouldBe(0);
        user.LockoutEnd.ShouldBeNull();
        user.IsLockedOut(Now).ShouldBeFalse();
    }

    [Fact]
    public void GrantRole_is_idempotent_and_adds_new_roles()
    {
        var user = User.Create("dm@caroteka.test", "DungeonMaster", "hash", Now);

        user.GrantRole(AppRole.DungeonMaster);
        user.GrantRole(AppRole.DungeonMaster);
        user.GrantRole(AppRole.Player);

        user.Roles.Select(r => r.Role).ShouldBe([AppRole.Player, AppRole.DungeonMaster], ignoreOrder: true);
    }

    [Fact]
    public void RevokeRole_throws_when_removing_player_role()
    {
        var user = User.Create("dm@caroteka.test", "DungeonMaster", "hash", Now);

        Should.Throw<DomainException>(() => user.RevokeRole(AppRole.Player));
    }

    [Fact]
    public void RevokeRole_removes_non_player_role_and_is_idempotent()
    {
        var user = User.Create("dm@caroteka.test", "DungeonMaster", "hash", Now);
        user.GrantRole(AppRole.DungeonMaster);

        user.RevokeRole(AppRole.DungeonMaster);
        user.RevokeRole(AppRole.DungeonMaster);

        user.Roles.Select(r => r.Role).ShouldBe([AppRole.Player]);
    }

    [Fact]
    public void ChangeEmail_rejects_same_normalized_email()
    {
        var user = User.Create("bilbo@shire.test", "Bilbo", "hash", Now);

        Should.Throw<DomainException>(() => user.ChangeEmail("BILBO@shire.test"));
    }

    [Fact]
    public void ChangeEmail_updates_email_and_normalized_email()
    {
        var user = User.Create("bilbo@shire.test", "Bilbo", "hash", Now);

        user.ChangeEmail("  Bilbo.Baggins@Shire.Test ");

        user.Email.ShouldBe("Bilbo.Baggins@Shire.Test");
        user.NormalizedEmail.ShouldBe("bilbo.baggins@shire.test");
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("invalid user")]
    [InlineData("user@name")]
    public void Create_rejects_invalid_username(string userName)
    {
        Should.Throw<DomainException>(() => User.Create("a@b.test", userName, "hash", Now));
    }

    [Fact]
    public void Create_assigns_a_random_security_stamp()
    {
        var first = User.Create("frodo@shire.test", "Frodo", "hash", Now);
        var second = User.Create("sam@shire.test", "Samwise", "hash", Now);

        first.SecurityStamp.ShouldNotBe(Guid.Empty);
        first.SecurityStamp.ShouldNotBe(second.SecurityStamp);
    }

    [Fact]
    public void RotateSecurityStamp_replaces_the_stamp()
    {
        var user = User.Create("frodo@shire.test", "Frodo", "hash", Now);
        var original = user.SecurityStamp;

        user.RotateSecurityStamp();

        user.SecurityStamp.ShouldNotBe(original);
        user.SecurityStamp.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void ChangePassword_rotates_security_stamp()
    {
        var user = User.Create("frodo@shire.test", "Frodo", "hash", Now);
        var original = user.SecurityStamp;

        user.ChangePassword("new-hash");

        user.PasswordHash.ShouldBe("new-hash");
        user.SecurityStamp.ShouldNotBe(original);
    }

    [Fact]
    public void UpgradePasswordHash_keeps_security_stamp()
    {
        var user = User.Create("frodo@shire.test", "Frodo", "hash", Now);
        var original = user.SecurityStamp;

        user.UpgradePasswordHash("rehashed");

        user.PasswordHash.ShouldBe("rehashed");
        user.SecurityStamp.ShouldBe(original);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void UpgradePasswordHash_rejects_empty_hash(string hash)
    {
        var user = User.Create("frodo@shire.test", "Frodo", "hash", Now);

        Should.Throw<DomainException>(() => user.UpgradePasswordHash(hash));
    }

    [Fact]
    public void ChangeEmail_rotates_security_stamp()
    {
        var user = User.Create("frodo@shire.test", "Frodo", "hash", Now);
        var original = user.SecurityStamp;

        user.ChangeEmail("frodo.baggins@shire.test");

        user.SecurityStamp.ShouldNotBe(original);
    }

    [Fact]
    public void RevokeRole_rotates_security_stamp_only_when_a_role_is_removed()
    {
        var user = User.Create("dm@caroteka.test", "DungeonMaster", "hash", Now);
        user.GrantRole(AppRole.DungeonMaster);
        var afterGrant = user.SecurityStamp;

        user.RevokeRole(AppRole.Admin);
        user.SecurityStamp.ShouldBe(afterGrant);

        user.RevokeRole(AppRole.DungeonMaster);
        user.SecurityStamp.ShouldNotBe(afterGrant);
    }

    [Fact]
    public void GrantRole_keeps_security_stamp()
    {
        var user = User.Create("dm@caroteka.test", "DungeonMaster", "hash", Now);
        var original = user.SecurityStamp;

        user.GrantRole(AppRole.DungeonMaster);

        user.SecurityStamp.ShouldBe(original);
    }
}
