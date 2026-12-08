namespace Caroteka.Domain.Identity;

// The avatar is rendered by the frontend as an image source or link, so only https URLs and same-origin paths are
// accepted; javascript:, data:, protocol-relative (//host) and backslash tricks would otherwise reach the browser.
public static class AvatarUrlPolicy
{
    public static bool IsAllowed(string value)
    {
        if (value.Length == 0 || value.Any(char.IsControl) || value.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        if (value[0] == '/')
        {
            return value.Length == 1 || value[1] != '/';
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.Host.Length > 0
            && uri.UserInfo.Length == 0
            && value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }
}
