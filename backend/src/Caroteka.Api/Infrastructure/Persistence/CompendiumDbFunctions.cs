namespace Caroteka.Api.Infrastructure.Persistence;

public static class CompendiumDbFunctions
{
    // Translated to public.immutable_unaccent(text), the IMMUTABLE wrapper the trigram indexes are built on;
    // queries must use exactly lower(public.immutable_unaccent(column)) for the planner to pick those indexes.
    public static string? Unaccent(string? text) =>
        throw new InvalidOperationException($"{nameof(Unaccent)} can only be used in LINQ queries translated to SQL.");
}
