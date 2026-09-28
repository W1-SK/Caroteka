using System.Text.RegularExpressions;

namespace Caroteka.Api.Infrastructure.Correlation;

public static partial class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";

    private static readonly object ItemKey = new();

    public static bool IsAcceptable(string? value) => value is not null && Format().IsMatch(value);

    public static string Get(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) && value is string id ? id : context.TraceIdentifier;

    internal static void Set(HttpContext context, string value) => context.Items[ItemKey] = value;

    public static string New() => Guid.NewGuid().ToString("N");

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Format();
}
