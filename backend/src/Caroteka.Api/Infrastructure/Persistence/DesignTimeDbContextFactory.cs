using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Caroteka.Api.Infrastructure.Persistence;

// Lets dotnet-ef build the model without the API's startup validation (JWT secret etc.).
// Creating migrations needs no database; apply them with `--connection` or a migration bundle.
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>();
        options.UseCarotekaPostgres("Host=localhost;Database=caroteka");

        return new ApplicationDbContext(options.Options);
    }
}
