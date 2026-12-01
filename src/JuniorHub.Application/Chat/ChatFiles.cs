namespace JuniorHub.Application.Chat;

/// <summary>Keeps the chat's files. Only the API reads them back, for the members of the conversation.</summary>
public interface IChatFileStore
{
    /// <summary>Saves the bytes and returns where they are, relative to the store.</summary>
    Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken);

    /// <summary>The file, or null when it is gone.</summary>
    Stream? Open(string storagePath);
}

/// <summary>Signs an attachment's link so it opens without the access token (an image's src, a download), until it expires.</summary>
public interface IChatLinkSigner
{
    string Sign(Guid attachmentId, DateTime expiresUtc);

    bool IsValid(Guid attachmentId, long expires, string? signature, DateTime nowUtc);
}

/// <summary>What can be sent (decision of 27 Oct 2026): pictures up to 5 MB, other files up to 10 MB, 5 at a time.</summary>
public static class ChatFileRules
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const int MaxFiles = 5;
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(12);

    private static readonly Dictionary<string, string> Images = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
    };

    private static readonly Dictionary<string, string> Files = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".txt"] = "text/plain",
        [".csv"] = "text/csv",
        [".zip"] = "application/zip",
    };

    /// <summary>
    /// The type the file is served with, from its extension (never the browser's claim), or null when it is not allowed.
    /// A picture must also start like one, so a renamed file is not shown as an image.
    /// </summary>
    public static (string ContentType, bool IsImage)? Classify(string fileName, ReadOnlySpan<byte> head)
    {
        var extension = Path.GetExtension(fileName);
        if (Images.TryGetValue(extension, out var image))
            return LooksLike(image, head) ? (image, true) : null;
        return Files.TryGetValue(extension, out var file) ? (file, false) : null;
    }

    public static long MaxBytes(bool isImage) => isImage ? MaxImageBytes : MaxFileBytes;

    /// <summary>The name without folders or characters a download header cannot carry, at most 200 characters.</summary>
    public static string CleanName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/')).Trim();
        name = new string(name.Where(c => !char.IsControl(c) && c is not ('"' or '/' or ':' or '*' or '?' or '<' or '>' or '|')).ToArray());
        if (name.Length == 0) name = "file";
        if (name.Length <= 200) return name;
        var extension = Path.GetExtension(name);
        return name[..(200 - extension.Length)] + extension;
    }

    private static bool LooksLike(string contentType, ReadOnlySpan<byte> head) => contentType switch
    {
        "image/jpeg" => head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF,
        "image/png" => head.Length >= 8 && head[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
        "image/gif" => head.Length >= 4 && head[0] == 'G' && head[1] == 'I' && head[2] == 'F' && head[3] == '8',
        "image/webp" => head.Length >= 12 && head[0] == 'R' && head[1] == 'I' && head[2] == 'F' && head[3] == 'F'
                        && head[8] == 'W' && head[9] == 'E' && head[10] == 'B' && head[11] == 'P',
        _ => false,
    };
}
