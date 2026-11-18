using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Net.Http.Headers;

namespace Caroteka.Api.Features.Compendium.Search;

public static class CompendiumCaching
{
    public const string FiltersPolicy = "compendium-filters";

    public static readonly TimeSpan FiltersLifetime = TimeSpan.FromMinutes(5);

    public static IServiceCollection AddCompendiumCaching(this IServiceCollection services) =>
        services.AddOutputCache(options => options.AddPolicy(FiltersPolicy, new AnonymousOnlyPolicy()));

    // Caches anonymous responses per language. Authenticated requests bypass lookup and storage: the metadata
    // covers official content only and is the same for everyone today, but a personalised response must never
    // reach the shared cache if that changes.
    private sealed class AnonymousOnlyPolicy : IOutputCachePolicy
    {
        public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
        {
            var request = context.HttpContext.Request;
            var cacheable = HttpMethods.IsGet(request.Method) && !request.Headers.ContainsKey(HeaderNames.Authorization);

            context.EnableOutputCaching = true;
            context.AllowCacheLookup = cacheable;
            context.AllowCacheStorage = cacheable;
            context.AllowLocking = true;
            context.ResponseExpirationTimeSpan = FiltersLifetime;
            context.CacheVaryByRules.QueryKeys = "language";
            return ValueTask.CompletedTask;
        }

        public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellation) => ValueTask.CompletedTask;

        public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellation)
        {
            if (context.HttpContext.Response.StatusCode != StatusCodes.Status200OK)
            {
                context.AllowCacheStorage = false;
            }

            return ValueTask.CompletedTask;
        }
    }
}
