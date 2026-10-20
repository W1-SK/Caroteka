namespace Caroteka.Api.Infrastructure.Security;

public interface ICurrentUser
{
    Guid? UserId { get; }

    bool IsAuthenticated { get; }
}
