namespace Caroteka.Api.Infrastructure.Persistence;

public static class CompendiumDbFunctions
{
    // Translated to public.immutable_unaccent(text), the IMMUTABLE wrapper the trigram indexes are built on;
    // queries must use exactly lower(public.immutable_unaccent(column)) for the planner to pick those indexes.
    public static string? Unaccent(string? text) =>
        throw new InvalidOperationException($"{nameof(Unaccent)} can only be used in LINQ queries translated to SQL.");

    // SQL lower(); string.ToLower() would be flagged as culture-dependent although it never runs in .NET.
    public static string? Lower(string? text) =>
        throw new InvalidOperationException($"{nameof(Lower)} can only be used in LINQ queries translated to SQL.");

    // pg_trgm similarity (0..1), used to rank quick-search hits.
    public static double Similarity(string? left, string? right) =>
        throw new InvalidOperationException($"{nameof(Similarity)} can only be used in LINQ queries translated to SQL.");
}
