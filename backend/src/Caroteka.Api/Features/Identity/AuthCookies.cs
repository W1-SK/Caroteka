namespace Caroteka.Api.Features.Identity;

public static class AuthCookies
{
    public static void SetRefreshToken(HttpResponse response, string rawToken, DateTimeOffset expiresAt, AuthOptions options) =>
        response.Cookies.Append(RefreshCookieOptions.CookieName, rawToken, BuildOptions(options, expiresAt));

    public static void ClearRefreshToken(HttpResponse response, AuthOptions options) =>
        response.Cookies.Delete(RefreshCookieOptions.CookieName, BuildOptions(options, expiresAt: null));

    private static CookieOptions BuildOptions(AuthOptions options, DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = options.RefreshCookie.SameSite,
        Path = RefreshCookieOptions.CookiePath,
        Expires = expiresAt,
    };
}
