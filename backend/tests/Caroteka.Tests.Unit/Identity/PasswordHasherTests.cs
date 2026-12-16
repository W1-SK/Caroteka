using System.Diagnostics;
using Caroteka.Api.Features.Identity;
using Caroteka.Api.Infrastructure.Errors;
using Microsoft.Extensions.Options;

namespace Caroteka.Tests.Unit.Identity;

public sealed class PasswordHasherTests : IDisposable
{
    private readonly List<PasswordHashingGate> _gates = [];
    private readonly PasswordHasher _hasher;

    public PasswordHasherTests() => _hasher = CreateHasher(memoryKiB: 1024, iterations: 1, parallelism: 1, maxConcurrency: 2);

    public void Dispose()
    {
        foreach (var gate in _gates)
        {
            gate.Dispose();
        }
    }

    [Fact]
    public async Task Hash_uses_standard_phc_argon2id_format_and_verifies_round_trip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var encoded = await _hasher.HashAsync("CorrectHorseBattery99!", cancellationToken);

        encoded.ShouldStartWith("$argon2id$v=19$m=1024,t=1,p=1$");
        encoded.Split('$').Length.ShouldBe(6);
        (await _hasher.VerifyAsync("CorrectHorseBattery99!", encoded, cancellationToken)).ShouldBeTrue();
        (await _hasher.VerifyAsync("WrongPassword99!", encoded, cancellationToken)).ShouldBeFalse();
        _hasher.NeedsRehash(encoded).ShouldBeFalse();
    }

    [Fact]
    public async Task Hash_generates_unique_salts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var hash1 = await _hasher.HashAsync("SamePassword123!", cancellationToken);
        var hash2 = await _hasher.HashAsync("SamePassword123!", cancellationToken);

        hash1.ShouldNotBe(hash2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-phc-string")]
    [InlineData("$2a$12$abcdefghijklmnopqrstuv123456789012345678901234567890")]
    [InlineData("$argon2i$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=18$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=1024,t=1,p=1$bad*base64$aGFzaGhhc2hoYXNoaGFzaA")]
    public async Task Malformed_or_unsupported_hashes_fail_verification_and_request_rehash(string invalidHash)
    {
        (await _hasher.VerifyAsync("CorrectHorseBattery99!", invalidHash, TestContext.Current.CancellationToken)).ShouldBeFalse();
        _hasher.NeedsRehash(invalidHash).ShouldBeTrue();
    }

    [Fact]
    public async Task NeedsRehash_detects_parameter_changes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var encoded = await _hasher.HashAsync("CorrectHorseBattery99!", cancellationToken);

        var upgraded = CreateHasher(memoryKiB: 19456, iterations: 2, parallelism: 1, maxConcurrency: 2);

        upgraded.NeedsRehash(encoded).ShouldBeTrue();
        (await upgraded.VerifyAsync("CorrectHorseBattery99!", encoded, cancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task VerifyDummy_completes_without_throwing()
    {
        await _hasher.VerifyDummyAsync("SomePassword123!", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Hash_and_verify_fail_with_503_exception_when_no_slot_frees_up_within_the_queue_timeout()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (hasher, gate) = CreateHasherWithGate(maxConcurrency: 1, queueTimeoutSeconds: 1);
        var encoded = await hasher.HashAsync("CorrectHorseBattery99!", cancellationToken);

        using (await gate.EnterAsync(cancellationToken))
        {
            var stopwatch = Stopwatch.StartNew();
            var busy = await Should.ThrowAsync<ServiceUnavailableException>(() => hasher.VerifyAsync("CorrectHorseBattery99!", encoded, cancellationToken));
            stopwatch.Elapsed.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
            busy.RetryAfter.ShouldBe(PasswordHashingGate.RetryAfter);

            await Should.ThrowAsync<ServiceUnavailableException>(() => hasher.HashAsync("CorrectHorseBattery99!", cancellationToken));
            await Should.ThrowAsync<ServiceUnavailableException>(() => hasher.VerifyDummyAsync("CorrectHorseBattery99!", cancellationToken));
        }

        (await hasher.VerifyAsync("CorrectHorseBattery99!", encoded, cancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task Failed_operations_release_their_slot()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (hasher, gate) = CreateHasherWithGate(maxConcurrency: 1, queueTimeoutSeconds: 1);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            (await hasher.VerifyAsync("Wrong", "$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA", cancellationToken)).ShouldBeFalse();
        }

        using var slot = await gate.EnterAsync(cancellationToken);
    }

    [Fact]
    public async Task Disposing_a_slot_twice_releases_it_only_once()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (_, gate) = CreateHasherWithGate(maxConcurrency: 2, queueTimeoutSeconds: 1);

        var first = await gate.EnterAsync(cancellationToken);
        first.Dispose();
        first.Dispose();

        using var held1 = await gate.EnterAsync(cancellationToken);
        using var held2 = await gate.EnterAsync(cancellationToken);
        await Should.ThrowAsync<ServiceUnavailableException>(() => gate.EnterAsync(cancellationToken));
    }

    private PasswordHasher CreateHasher(int memoryKiB, int iterations, int parallelism, int maxConcurrency) =>
        CreateHasherWithGate(maxConcurrency, queueTimeoutSeconds: 10, memoryKiB, iterations, parallelism).Hasher;

    private (PasswordHasher Hasher, PasswordHashingGate Gate) CreateHasherWithGate(
        int maxConcurrency, int queueTimeoutSeconds, int memoryKiB = 1024, int iterations = 1, int parallelism = 1)
    {
        var options = Options.Create(new AuthOptions
        {
            PasswordHashing = new PasswordHashingOptions
            {
                MemoryKiB = memoryKiB,
                Iterations = iterations,
                Parallelism = parallelism,
                MaxConcurrency = maxConcurrency,
                QueueTimeoutSeconds = queueTimeoutSeconds,
            },
        });
        var gate = new PasswordHashingGate(options);
        _gates.Add(gate);
        return (new PasswordHasher(options, gate), gate);
    }
}
