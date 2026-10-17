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
}
