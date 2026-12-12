using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace Monolith.Application.Abstractions.Storage;

/// <summary>Checks the first bytes of a file against the format's magic number.</summary>
public delegate bool HeaderMatcher(ReadOnlySpan<byte> header);

public sealed record FileTypeInfo(string ContentType, HeaderMatcher MatchesHeader);

/// <summary>
/// The only file types the template knows how to verify. Extension and declared Content-Type are both client-controlled,
/// so each type carries a content signature check; a type without one cannot be allowed. SVG/HTML are absent on purpose
/// (scriptable content served from your origin is an XSS vector).
/// </summary>
public static class KnownFileTypes
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    private static readonly FileTypeInfo Jpeg = new("image/jpeg", static h => h.StartsWith(JpegSignature));
    private static readonly FileTypeInfo Png = new("image/png", static h => h.StartsWith(PngSignature));
    private static readonly FileTypeInfo Gif = new("image/gif", static h => h.StartsWith("GIF87a"u8) || h.StartsWith("GIF89a"u8));
    private static readonly FileTypeInfo Pdf = new("application/pdf", static h => h.StartsWith("%PDF-"u8));

    // WebP is a RIFF container: "RIFF" + 4-byte size + "WEBP".
    private static readonly FileTypeInfo WebP = new("image/webp",
        static h => h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h.Slice(8, 4).SequenceEqual("WEBP"u8));

    private static readonly FrozenDictionary<string, FileTypeInfo> ByExtension = new Dictionary<string, FileTypeInfo>
    {
        [".jpg"] = Jpeg,
        [".jpeg"] = Jpeg,
        [".png"] = Png,
        [".gif"] = Gif,
        [".webp"] = WebP,
        [".pdf"] = Pdf
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Extension to content type, used to restrict the static file middleware to exactly these types.</summary>
    public static IReadOnlyDictionary<string, string> ContentTypesByExtension { get; } =
        ByExtension.ToFrozenDictionary(p => p.Key, p => p.Value.ContentType, StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(string extension, [NotNullWhen(true)] out FileTypeInfo? info) =>
        ByExtension.TryGetValue(extension, out info);
}
