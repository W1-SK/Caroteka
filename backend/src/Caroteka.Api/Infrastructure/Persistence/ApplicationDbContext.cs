using Caroteka.Api.Features.Compendium;
using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Persistence;

public sealed class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    IOptions<CompendiumOptions>? compendium = null) : DbContext(options)
{
    // Referenced from the query filters, so EF reads it per context instance instead of baking it into the model.
    private readonly bool _srdOnly = compendium?.Value.SrdOnly ?? false;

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

        modelBuilder.HasDbFunction(typeof(CompendiumDbFunctions).GetMethod(nameof(CompendiumDbFunctions.Lower))!)
            .HasName("lower")
            .IsBuiltIn();

        ApplyCompendiumFilters<Spell>(modelBuilder);
        ApplyCompendiumFilters<Monster>(modelBuilder);
        ApplyCompendiumFilters<Item>(modelBuilder);
        ApplyCompendiumFilters<CharacterClass>(modelBuilder);
        ApplyCompendiumFilters<Race>(modelBuilder);
        ApplyCompendiumFilters<Background>(modelBuilder);
        ApplyCompendiumFilters<Feat>(modelBuilder);
        ApplyCompendiumFilters<Condition>(modelBuilder);
        ApplyCompendiumFilters<Book>(modelBuilder);
        ApplyCompendiumFilters<Adventure>(modelBuilder);
    }

    private void ApplyCompendiumFilters<TEntry>(ModelBuilder modelBuilder)
        where TEntry : CompendiumEntry
    {
        var entity = modelBuilder.Entity<TEntry>();
        entity.HasQueryFilter(CompendiumQueryFilters.SrdOnly, entry => !_srdOnly || entry.IsSrd);

        // TODO: let owners (and campaign members) see their homebrew once users exist (A5/B1)
        entity.HasQueryFilter(CompendiumQueryFilters.Visibility, entry => entry.OwnerUserId == null);
    }
}
