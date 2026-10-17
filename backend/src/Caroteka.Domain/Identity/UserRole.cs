namespace Caroteka.Domain.Identity;

public sealed class UserRole
{
    private UserRole()
    {
    }

    internal UserRole(Guid userId, AppRole role)
    {
        UserId = userId;
        Role = role;
    }

    public Guid UserId { get; private set; }

    public AppRole Role { get; private set; }
}
