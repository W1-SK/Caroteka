using Caroteka.Api.Features.Compendium;
using Caroteka.Api.Features.Compendium.Search;
using Caroteka.Api.Infrastructure.Security;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Compendium;
using Caroteka.Domain.Identity;
using Caroteka.Domain.Spellbooks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Persistence;

public sealed class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    IOptions<CompendiumOptions>? compendium = null,
    ICurrentUser? currentUser = null) : DbContext(options)
{
    // Referenced from the query filters, so EF reads them per context instance instead of baking them into the model.
    // Without options the lock stays on; tools that need every row (the importer) use IgnoreQueryFilters().
    private readonly bool _srdOnly = compendium?.Value.SrdOnly ?? true;

    // Read lazily: EF evaluates it on every query execution. Authentication itself queries this scoped context
    // before HttpContext.User is set, so a value captured in the constructor would stay anonymous for the request.
    private Guid? CurrentUserId => currentUser?.UserId;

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

    public DbSet<CompendiumSearchEntry> CompendiumSearch => Set<CompendiumSearchEntry>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Character> Characters => Set<Character>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<CampaignMember> CampaignMembers => Set<CampaignMember>();

    public DbSet<DmNote> DmNotes => Set<DmNote>();

    public DbSet<Spellbook> Spellbooks => Set<Spellbook>();

    public DbSet<SpellbookSpell> SpellbookSpells => Set<SpellbookSpell>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        modelBuilder.HasDbFunction(typeof(CompendiumDbFunctions).GetMethod(nameof(CompendiumDbFunctions.Unaccent))!)
            .HasName("immutable_unaccent")
            .HasSchema("public");

        modelBuilder.HasDbFunction(typeof(CompendiumDbFunctions).GetMethod(nameof(CompendiumDbFunctions.Lower))!)
            .HasName("lower")
            .IsBuiltIn();

        modelBuilder.HasDbFunction(typeof(CompendiumDbFunctions).GetMethod(nameof(CompendiumDbFunctions.Similarity))!)
            .HasName("similarity")
            .HasSchema("public");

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

        // The view has no base class in common with the tables, so it repeats the same two filters.
        var search = modelBuilder.Entity<CompendiumSearchEntry>();
        search.HasQueryFilter(CompendiumQueryFilters.SrdOnly, entry => !_srdOnly || entry.IsSrd);
        search.HasQueryFilter(
            CompendiumQueryFilters.Visibility,
            entry => entry.OwnerUserId == null || (CurrentUserId != null && entry.OwnerUserId == CurrentUserId));
    }

    private void ApplyCompendiumFilters<TEntry>(ModelBuilder modelBuilder)
        where TEntry : CompendiumEntry
    {
        var entity = modelBuilder.Entity<TEntry>();
        entity.HasQueryFilter(CompendiumQueryFilters.SrdOnly, entry => !_srdOnly || entry.IsSrd);

        // TODO: let campaign members see shared homebrew in B1
        entity.HasQueryFilter(
            CompendiumQueryFilters.Visibility,
            entry => entry.OwnerUserId == null || (CurrentUserId != null && entry.OwnerUserId == CurrentUserId));
    }
}
