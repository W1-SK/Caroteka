namespace Caroteka.Api.Infrastructure.Configuration;

public static class HostEnvironmentExtensions
{
    public const string Testing = "Testing";

    public static bool IsDevelopmentOrTesting(this IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment(Testing);
}
