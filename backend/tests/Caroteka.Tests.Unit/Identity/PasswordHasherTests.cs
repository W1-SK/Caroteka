using Caroteka.Api.Features.Identity;
using Microsoft.Extensions.Options;

namespace Caroteka.Tests.Unit.Identity;

public sealed class PasswordHasherTests : IDisposable
{
    private readonly PasswordHasher _hasher = CreateHasher(memoryKiB: 1024, iterations: 1, parallelism: 1, maxConcurrency: 2);

    public void Dispose() => _hasher.Dispose();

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

        using var upgraded = CreateHasher(memoryKiB: 19456, iterations: 2, parallelism: 1, maxConcurrency: 2);

        upgraded.NeedsRehash(encoded).ShouldBeTrue();
        (await upgraded.VerifyAsync("CorrectHorseBattery99!", encoded, cancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task VerifyDummy_completes_without_throwing()
    {
        await _hasher.VerifyDummyAsync("SomePassword123!", TestContext.Current.CancellationToken);
    }

    private static PasswordHasher CreateHasher(int memoryKiB, int iterations, int parallelism, int maxConcurrency) =>
        new(Options.Create(new AuthOptions
        {
            PasswordHashing = new PasswordHashingOptions
            {
                MemoryKiB = memoryKiB,
                Iterations = iterations,
                Parallelism = parallelism,
                MaxConcurrency = maxConcurrency,
            },
        }));
}
