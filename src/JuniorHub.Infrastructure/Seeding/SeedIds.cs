using System.Security.Cryptography;
using System.Text;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Stable ids for seed rows, derived from readable keys (a name-based UUID, RFC 4122 version 5).
/// The same key always gives the same id, so ids survive every reset and the demo routes can rely on them.
/// </summary>
internal static class SeedIds
{
    private static readonly Guid Namespace = Guid.Parse("6f1c3c9e-2b1a-4f7e-9a51-4a1d2c7b9e10");

    public static Guid For(string kind, string key)
    {
        var name = Encoding.UTF8.GetBytes($"{kind}:{key}".ToLowerInvariant());
        var data = Namespace.ToByteArray(bigEndian: true).Concat(name).ToArray();
        var hash = SHA1.HashData(data);

        var bytes = hash[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50); // version 5
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC 4122 variant
        return new Guid(bytes, bigEndian: true);
    }
}
