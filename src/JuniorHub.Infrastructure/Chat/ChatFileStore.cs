using System.Security.Cryptography;
using System.Text;
using JuniorHub.Application.Chat;
using JuniorHub.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Chat;

/// <summary>Chat:FilesPath, the folder of the chat's files. The default is App_Data/chat-files under the app, which a deploy keeps.</summary>
public sealed class ChatOptions
{
    public const string SectionName = "Chat";

    public string? FilesPath { get; init; }
}

/// <summary>
/// The chat's files on the server's disk, in month folders under random names. The folder is never served as static files:
/// the API checks each link first.
/// </summary>
internal sealed class DiskChatFileStore(IOptions<ChatOptions> options) : IChatFileStore
{
    private readonly string root = Path.GetFullPath(
        string.IsNullOrWhiteSpace(options.Value.FilesPath) ? Path.Combine(AppContext.BaseDirectory, "App_Data", "chat-files") : options.Value.FilesPath);

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var relative = Path.Combine(now.ToString("yyyy"), now.ToString("MM"), Guid.NewGuid().ToString("N") + extension);
        var full = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using (var file = File.Create(full)) await content.CopyToAsync(file, cancellationToken);
        return relative.Replace('\\', '/');
    }

    public Stream? Open(string storagePath)
    {
        var full = Path.GetFullPath(Path.Combine(root, storagePath));
        if (!full.StartsWith(root, StringComparison.Ordinal) || !File.Exists(full)) return null;
        return File.OpenRead(full);
    }
}

/// <summary>HMAC-SHA256 of the attachment and the expiry, with a key derived from the JWT signing key.</summary>
internal sealed class HmacChatLinkSigner(IOptions<JwtOptions> jwt) : IChatLinkSigner
{
    private readonly byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes("chat-files:" + jwt.Value.SigningKey));

    public string Sign(Guid attachmentId, DateTime expiresUtc) =>
        Signature(attachmentId, new DateTimeOffset(expiresUtc, TimeSpan.Zero).ToUnixTimeSeconds());

    public bool IsValid(Guid attachmentId, long expires, string? signature, DateTime nowUtc)
    {
        if (string.IsNullOrEmpty(signature) || DateTimeOffset.FromUnixTimeSeconds(Math.Max(0, expires)).UtcDateTime < nowUtc) return false;
        var expected = Encoding.ASCII.GetBytes(Signature(attachmentId, expires));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(signature));
    }

    private string Signature(Guid attachmentId, long expires) =>
        Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{attachmentId:N}.{expires}")))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
