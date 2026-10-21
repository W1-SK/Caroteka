using Caroteka.Api.Infrastructure.Configuration;
using Caroteka.Api.Infrastructure.Errors;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

public sealed class RefreshCookieOriginCheck(IOptions<FrontendCorsOptions> corsOptions)
{
    public void EnsureAllowed(HttpRequest request)
    {
        var allowed = corsOptions.Value.AllowedOrigins
            .Select(NormalizeOrigin)
            .Where(origin => origin is not null)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var originHeader = request.Headers.Origin;
        if (originHeader.Count > 0)
        {
            if (originHeader.Count != 1
                || NormalizeOrigin(originHeader[0]) is not { } origin
                || !allowed.Contains(origin))
            {
                throw new ForbiddenException("Cross-site cookie requests are not allowed.");
            }

            return;
        }

        var refererHeader = request.Headers.Referer;
        if (refererHeader.Count == 1
            && NormalizeOrigin(refererHeader[0]) is { } refererOrigin
            && allowed.Contains(refererOrigin))
        {
            return;
        }

        throw new ForbiddenException("Cross-site cookie requests require an allowed Origin or Referer.");
    }

    internal static string? NormalizeOrigin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }
}
