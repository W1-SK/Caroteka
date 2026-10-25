using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace Caroteka.Api.Features.Identity;

public sealed class PasswordHasher : IDisposable
{
    public const int Argon2Version = 19;
    public const int SaltSizeBytes = 16;
    public const int HashSizeBytes = 32;

    private const int MaxAcceptedIterations = 32;
    private const int MaxAcceptedParallelism = 16;

    private readonly int _memoryKiB;
    private readonly int _iterations;
    private readonly int _parallelism;
    private readonly SemaphoreSlim _concurrencyGate;
    private readonly Lazy<string> _dummyHash;

    public PasswordHasher(IOptions<AuthOptions> authOptions)
    {
        var settings = authOptions.Value.PasswordHashing;
        _memoryKiB = settings.MemoryKiB;
        _iterations = settings.Iterations;
        _parallelism = settings.Parallelism;
        _concurrencyGate = new SemaphoreSlim(settings.MaxConcurrency, settings.MaxConcurrency);
        _dummyHash = new Lazy<string>(() => ComputeEncodedHash("dummy-timing-guard-password", _memoryKiB, _iterations, _parallelism));
    }

    public async Task<string> HashAsync(string password, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        await _concurrencyGate.WaitAsync(cancellationToken);
        try
        {
            return ComputeEncodedHash(password, _memoryKiB, _iterations, _parallelism);
        }
        finally
        {
            _concurrencyGate.Release();
        }
    }

    public async Task<bool> VerifyAsync(string password, string encodedHash, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password) || !TryParsePhc(encodedHash, out var memoryKiB, out var iterations, out var parallelism, out var salt, out var expectedHash))
        {
            return false;
        }

        await _concurrencyGate.WaitAsync(cancellationToken);
        try
        {
            var actualHash = DeriveKey(password, salt, memoryKiB, iterations, parallelism, expectedHash.Length);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        finally
        {
            _concurrencyGate.Release();
        }
    }

    public async Task VerifyDummyAsync(string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password))
        {
            return;
        }

        await VerifyAsync(password, _dummyHash.Value, cancellationToken);
    }

    public bool NeedsRehash(string encodedHash)
    {
        if (!TryParsePhc(encodedHash, out var memoryKiB, out var iterations, out var parallelism, out var salt, out var hash))
        {
            return true;
        }

        return salt.Length != SaltSizeBytes
            || hash.Length != HashSizeBytes
            || memoryKiB != _memoryKiB
            || iterations != _iterations
            || parallelism != _parallelism;
    }

    public void Dispose() => _concurrencyGate.Dispose();

    internal static string FormatHashForTesting(string password, int memoryKiB, int iterations, int parallelism) =>
        ComputeEncodedHash(password, memoryKiB, iterations, parallelism);

    private static string ComputeEncodedHash(string password, int memoryKiB, int iterations, int parallelism)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = DeriveKey(password, salt, memoryKiB, iterations, parallelism, HashSizeBytes);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"$argon2id$v={Argon2Version}$m={memoryKiB},t={iterations},p={parallelism}${ToBase64NoPadding(salt)}${ToBase64NoPadding(hash)}");
    }

    private static byte[] DeriveKey(string password, byte[] salt, int memoryKiB, int iterations, int parallelism, int outputLength)
    {
        var parameters = new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13)
            .WithMemoryAsKB(memoryKiB)
            .WithIterations(iterations)
            .WithParallelism(parallelism)
            .WithSalt(salt)
            .Build();

        var generator = new Argon2BytesGenerator();
        generator.Init(parameters);

        var output = new byte[outputLength];
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        try
        {
            generator.GenerateBytes(passwordBytes, output);
            return output;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    private static bool TryParsePhc(
        string? encodedHash,
        out int memoryKiB,
        out int iterations,
        out int parallelism,
        out byte[] salt,
        out byte[] hash)
    {
        memoryKiB = iterations = parallelism = 0;
        salt = hash = [];

        if (string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        // PHC format: $argon2id$v=19$m=...,t=...,p=...$<salt>$<hash>
        var parts = encodedHash.Split('$');
        if (parts.Length != 6 || parts[0].Length != 0 || !string.Equals(parts[1], "argon2id", StringComparison.Ordinal))
        {
            return false;
        }

        if (!parts[2].StartsWith("v=", StringComparison.Ordinal)
            || !int.TryParse(parts[2].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            || version != Argon2Version)
        {
            return false;
        }

        var paramParts = parts[3].Split(',');
        if (paramParts.Length != 3
            || !TryParseParam(paramParts[0], "m=", out memoryKiB)
            || !TryParseParam(paramParts[1], "t=", out iterations)
            || !TryParseParam(paramParts[2], "p=", out parallelism))
        {
            return false;
        }

        if (parallelism <= 0 || parallelism > MaxAcceptedParallelism
            || iterations <= 0 || iterations > MaxAcceptedIterations
            || memoryKiB < 8 * parallelism || memoryKiB > PasswordHashingOptions.MaximumMemoryKiB)
        {
            return false;
        }

        return TryFromBase64NoPadding(parts[4], out salt)
            && TryFromBase64NoPadding(parts[5], out hash)
            && salt.Length >= 8
            && hash.Length >= 16;
    }

    private static bool TryParseParam(string token, string prefix, out int value)
    {
        value = 0;
        return token.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(token.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static string ToBase64NoPadding(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=');

    private static bool TryFromBase64NoPadding(string value, out byte[] bytes)
    {
        if (string.IsNullOrEmpty(value) || value.Contains('=', StringComparison.Ordinal))
        {
            bytes = [];
            return false;
        }

        var padded = (value.Length % 4) switch
        {
            2 => value + "==",
            3 => value + "=",
            0 => value,
            _ => null,
        };

        if (padded is null)
        {
            bytes = [];
            return false;
        }

        try
        {
            bytes = Convert.FromBase64String(padded);
            return true;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }
}
