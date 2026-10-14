using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Net.Http.Headers;

namespace Caroteka.Api.Features.Compendium.Search;

public static class CompendiumCaching
{
    public const string FiltersPolicy = "compendium-filters";

    public static readonly TimeSpan FiltersLifetime = TimeSpan.FromMinutes(5);

    public static IServiceCollection AddCompendiumCaching(this IServiceCollection services) =>
        services.AddOutputCache(options => options.AddPolicy(FiltersPolicy, new AnonymousOnlyPolicy()));

    // Caches anonymous responses per language. A request with credentials neither reads nor writes the cache,
    // so a future personalised response (own homebrew) can never be served to someone else.
    // TODO: revisit once homebrew becomes visible to its owner (A5/B1); anonymous output must stay owner-free.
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
