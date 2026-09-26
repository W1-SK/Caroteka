using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options);
