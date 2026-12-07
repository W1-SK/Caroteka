using Caroteka.Api.Infrastructure.Errors;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

// Bounds parallel Argon2 computations (each holds MemoryKiB of RAM). Waiting is bounded too: under a login flood a
// request that cannot get a slot fails fast with 503 instead of queueing until the client or proxy times out.
public sealed class PasswordHashingGate : IDisposable
{
    public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _slots;
    private readonly TimeSpan _queueTimeout;

    public PasswordHashingGate(IOptions<AuthOptions> authOptions)
    {
        var settings = authOptions.Value.PasswordHashing;
        _slots = new SemaphoreSlim(settings.MaxConcurrency, settings.MaxConcurrency);
        _queueTimeout = TimeSpan.FromSeconds(settings.QueueTimeoutSeconds);
    }

    public async Task<Slot> EnterAsync(CancellationToken cancellationToken)
    {
        if (!await _slots.WaitAsync(_queueTimeout, cancellationToken))
        {
            throw new ServiceUnavailableException("The server is busy processing other sign-in requests. Try again shortly.", RetryAfter);
        }

        return new Slot(_slots);
    }

    public void Dispose() => _slots.Dispose();

    public readonly struct Slot(SemaphoreSlim slots) : IDisposable
    {
        public void Dispose() => slots.Release();
    }
}
