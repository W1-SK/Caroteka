using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Infrastructure.Persistence;

public static class DbContextOptionsBuilderExtensions
{
    // Shared by the DI registration and the design-time factory so migrations are generated
    // with exactly the provider settings and naming convention the application runs with.
    public static DbContextOptionsBuilder UseCarotekaPostgres(this DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention();
}
