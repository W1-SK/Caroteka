using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<Spell> Spells => Set<Spell>();

    public DbSet<Monster> Monsters => Set<Monster>();

    public DbSet<Item> Items => Set<Item>();

    public DbSet<CharacterClass> Classes => Set<CharacterClass>();

    public DbSet<Race> Races => Set<Race>();

    public DbSet<Background> Backgrounds => Set<Background>();

    public DbSet<Feat> Feats => Set<Feat>();

    public DbSet<Condition> Conditions => Set<Condition>();

    public DbSet<Book> Books => Set<Book>();

    public DbSet<Adventure> Adventures => Set<Adventure>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        modelBuilder.HasDbFunction(typeof(CompendiumDbFunctions).GetMethod(nameof(CompendiumDbFunctions.Unaccent))!)
            .HasName("immutable_unaccent")
            .HasSchema("public");
    }
}
