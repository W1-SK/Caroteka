using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Compendium;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using static Caroteka.Api.Infrastructure.Persistence.CompendiumDbFunctions;

namespace Caroteka.Api.Features.Compendium;

// Shared read path for the compendium collections: language selection, text search, paging and lookup by id.
// The public collections serve official content only; homebrew is read through its own endpoints.
// The SRD lock is a query filter that EF applies to every query built from the DbSet.
public sealed class CompendiumReader(ApplicationDbContext db, IOptions<CompendiumOptions> options)
{
    public ApplicationDbContext Db => db;

    public string ResolveLanguage(string? language) => language ?? options.Value.DefaultLanguage;

    // Returns the requested language and, for records that have no visible translation, the English original,
    // so a Czech listing is never missing the collections or entries that were not translated.
    public IQueryable<TEntry> Localized<TEntry>(string? language)
        where TEntry : CompendiumEntry
    {
        var set = db.Set<TEntry>().AsNoTracking().Where(entry => entry.OwnerUserId == null);
        var resolved = ResolveLanguage(language);
        if (resolved == CompendiumLanguage.English)
        {
            return set.Where(entry => entry.Language == CompendiumLanguage.English);
        }

        return set.Where(entry => entry.Language == resolved
            || (entry.Language == CompendiumLanguage.English
                && !db.Set<TEntry>().Any(translation => translation.Key == entry.Key && translation.Language == resolved)));
    }

    public static IQueryable<TEntry> ApplyCommonFilters<TEntry>(IQueryable<TEntry> entries, CompendiumQuery query)
        where TEntry : CompendiumEntry
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Same expression as the trigram indexes, so LIKE '%term%' can use them.
            var pattern = "%" + EscapeLike(query.Search.Trim()) + "%";
            entries = entries.Where(entry =>
                EF.Functions.Like(Lower(Unaccent(entry.Name))!, Lower(Unaccent(pattern))!, @"\")
                || EF.Functions.Like(Lower(Unaccent(entry.OriginalName))!, Lower(Unaccent(pattern))!, @"\"));
        }

        if (!string.IsNullOrWhiteSpace(query.Source))
        {
            var source = EscapeLike(query.Source.Trim());
            entries = entries.Where(entry => EF.Functions.ILike(entry.Source, source, @"\"));
        }

        return entries;
    }

    public static string? Token(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    public static IOrderedQueryable<TEntry> OrderBy<TEntry, TKey>(IQueryable<TEntry> entries, Expression<Func<TEntry, TKey>> key, SortOrder order)
        where TEntry : CompendiumEntry =>
        order == SortOrder.Desc ? entries.OrderByDescending(key) : entries.OrderBy(key);

    public static IOrderedQueryable<TEntry> ThenBy<TEntry, TKey>(IOrderedQueryable<TEntry> entries, Expression<Func<TEntry, TKey>> key, SortOrder order)
        where TEntry : CompendiumEntry =>
        order == SortOrder.Desc ? entries.ThenByDescending(key) : entries.ThenBy(key);

    // Name and id make the order total, so paging never repeats or skips rows with equal sort values.
    public static IQueryable<TEntry> ThenByName<TEntry>(IOrderedQueryable<TEntry> entries, SortOrder order)
        where TEntry : CompendiumEntry =>
        (order == SortOrder.Desc ? entries.ThenByDescending(entry => entry.Name) : entries.ThenBy(entry => entry.Name))
            .ThenBy(entry => entry.Id);

    public static IQueryable<TEntry> SortByNameOrSource<TEntry>(IQueryable<TEntry> entries, PageQuery query)
        where TEntry : CompendiumEntry =>
        string.Equals(query.SortBy, "source", StringComparison.OrdinalIgnoreCase)
            ? ThenByName(OrderBy(entries, entry => entry.Source, query.ResolvedSortOrder), query.ResolvedSortOrder)
            : OrderBy(entries, entry => entry.Name, query.ResolvedSortOrder).ThenBy(entry => entry.Id);

    public static async Task<PagedResult<TDto>> PageAsync<TEntry, TDto>(
        IQueryable<TEntry> sorted,
        PageQuery query,
        Expression<Func<TEntry, TDto>> projection,
        CancellationToken cancellationToken)
    {
        var total = await sorted.CountAsync(cancellationToken);
        var items = await sorted.Skip(query.Skip).Take(query.ResolvedPageSize).Select(projection).ToListAsync(cancellationToken);
        return PagedResult.Create(items, query, total);
    }

    public async Task<TDto> GetAsync<TEntry, TDto>(Guid id, Expression<Func<TEntry, TDto>> projection, string resource, CancellationToken cancellationToken)
        where TEntry : CompendiumEntry
        where TDto : CompendiumEntryDto =>
        await db.Set<TEntry>().AsNoTracking()
            .Where(entry => entry.Id == id && entry.OwnerUserId == null)
            .Select(WithDetailFields(projection))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For(resource);

    // The list projections leave Description and DataJson unset, so description_md and data_json
    // (up to hundreds of KB per class) are read for a single record only.
    internal static Expression<Func<TEntry, TDto>> WithDetailFields<TEntry, TDto>(Expression<Func<TEntry, TDto>> projection)
        where TEntry : CompendiumEntry
        where TDto : CompendiumEntryDto
    {
        if (projection.Body is not MemberInitExpression body)
        {
            throw new InvalidOperationException(
                $"Compendium projection to {typeof(TDto).Name} must be an object initializer (new {typeof(TDto).Name} {{ ... }}).");
        }

        var preBound = body.Bindings
            .Select(binding => binding.Member.Name)
            .FirstOrDefault(name => name is nameof(CompendiumEntryDto.Description) or nameof(CompendiumEntryDto.DataJson));
        if (preBound is not null)
        {
            throw new InvalidOperationException(
                $"Compendium list projection to {typeof(TDto).Name} must not bind {preBound}; it is added for the detail endpoint only.");
        }

        var entry = projection.Parameters[0];
        MemberBinding[] detail =
        [
            Expression.Bind(
                typeof(TDto).GetProperty(nameof(CompendiumEntryDto.Description))!,
                Expression.Property(entry, nameof(CompendiumEntry.DescriptionMd))),
            Expression.Bind(
                typeof(TDto).GetProperty(nameof(CompendiumEntryDto.DataJson))!,
                Expression.Property(entry, nameof(CompendiumEntry.DataJson))),
        ];
        return Expression.Lambda<Func<TEntry, TDto>>(body.Update(body.NewExpression, [.. body.Bindings, .. detail]), entry);
    }

    public static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
}
