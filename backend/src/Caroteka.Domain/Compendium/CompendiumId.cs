using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Caroteka.Domain.Compendium;

// Name-based UUID version 5 (RFC 9562, section 5.5). Ids must survive re-imports so that
// inventories and frontend links keep pointing at the same compendium record.
public static class CompendiumId
{
    public static readonly Guid Namespace = new("75522929-e92b-46ae-87c8-1323784e7214");

    public static Guid Create(CompendiumCategory category, string key, string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        // The category keeps e.g. the spell "shield|phb" and the item "shield|phb" apart.
        return CreateV5(Namespace, $"{category.ToKeyword()}:{key}|{language}");
    }

    [SuppressMessage("Security", "CA5350", Justification = "RFC 9562 mandates SHA-1 for UUIDv5; the hash identifies records and protects nothing.")]
    public static Guid CreateV5(Guid namespaceId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var nameBytes = Encoding.UTF8.GetBytes(name);
        var input = new byte[16 + nameBytes.Length];
        namespaceId.TryWriteBytes(input, bigEndian: true, out _);
        nameBytes.CopyTo(input, 16);

        Span<byte> hash = stackalloc byte[SHA1.HashSizeInBytes];
        SHA1.HashData(input, hash);

        var uuid = hash[..16];
        uuid[6] = (byte)((uuid[6] & 0x0F) | 0x50);
        uuid[8] = (byte)((uuid[8] & 0x3F) | 0x80);

        return new Guid(uuid, bigEndian: true);
    }
}
