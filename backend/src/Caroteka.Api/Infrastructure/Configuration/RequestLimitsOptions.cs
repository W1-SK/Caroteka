using Microsoft.Extensions.Options;

namespace Caroteka.Api.Infrastructure.Configuration;

public sealed class RequestLimitsOptions
{
    public const string SectionName = "RequestLimits";

    // Kestrel would otherwise accept 30 MB, which every endpoint without [RequestSizeLimit] (login, register,
    // campaigns, notes) would buffer and deserialize before validation runs.
    public const long DefaultMaxRequestBodyBytes = 1_048_576;

    public const long UpperBoundBytes = 30 * 1024 * 1024;

    public long MaxRequestBodyBytes { get; set; } = DefaultMaxRequestBodyBytes;
}

public sealed class RequestLimitsOptionsValidator : IValidateOptions<RequestLimitsOptions>
{
    public ValidateOptionsResult Validate(string? name, RequestLimitsOptions options) =>
        options.MaxRequestBodyBytes is > 0 and <= RequestLimitsOptions.UpperBoundBytes
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"RequestLimits:MaxRequestBodyBytes must be between 1 and {RequestLimitsOptions.UpperBoundBytes} bytes.");
}
