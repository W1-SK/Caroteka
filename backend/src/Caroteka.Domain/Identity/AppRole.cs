namespace Caroteka.Domain.Identity;

public enum AppRole
{
    Player,
    DungeonMaster,
    Admin,
}

public static class AppRoleNames
{
    public const string Player = nameof(AppRole.Player);
    public const string DungeonMaster = nameof(AppRole.DungeonMaster);
    public const string Admin = nameof(AppRole.Admin);

    public static bool TryParse(string? value, out AppRole role)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && Enum.TryParse(value.Trim(), ignoreCase: true, out role)
            && Enum.IsDefined(role))
        {
            return true;
        }

        role = default;
        return false;
    }
}
