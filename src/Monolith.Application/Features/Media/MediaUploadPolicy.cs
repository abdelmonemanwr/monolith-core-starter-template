using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Enums;
using Monolith.Domain.Results;

namespace Monolith.Application.Features.Media;

/// <summary>Outcome of the metadata checks; carries what the storage step needs.</summary>
public sealed record MediaUploadPlan(
    MediaCategory Category, string Extension, FileTypeInfo Type, long MaxSizeBytes, string StoredFileName);

/// <summary>
/// Upload rules in one provider-independent place (so swapping local disk for cloud storage keeps them). Two steps:
/// <see cref="Plan"/> checks client-supplied metadata, <see cref="Inspect"/> checks the actual bytes. Neither the
/// extension nor the Content-Type is trusted on its own; the content signature has the final say.
/// </summary>
public sealed class MediaUploadPolicy(IOptions<StorageSettings> options)
{
    public Result<MediaUploadPlan> Plan(MediaCategory category, string fileName, string contentType)
    {
        if (!options.Value.Categories.TryGetValue(category, out var rule))
            return Result.Failure<MediaUploadPlan>(StorageErrors.ExtensionNotAllowed);

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension.Length == 0
            || !rule.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
            || !KnownFileTypes.TryGet(extension, out var type))
            return Result.Failure<MediaUploadPlan>(StorageErrors.ExtensionNotAllowed);

        // "image/png; charset=binary" is still image/png: compare the media type only.
        var declared = contentType.Split(';', 2)[0].Trim();
        if (!string.Equals(declared, type.ContentType, StringComparison.OrdinalIgnoreCase))
            return Result.Failure<MediaUploadPlan>(StorageErrors.ContentTypeMismatch);

        // The stored name is generated: the client's file name never touches the file system, which removes
        // path traversal, reserved-name and overwrite attacks by construction. v7 keeps directory listings time-ordered.
        return new MediaUploadPlan(category, extension, type, rule.MaxSizeBytes, $"{Guid.CreateVersion7():N}{extension}");
    }

    /// <param name="plan">Result of <see cref="Plan"/>; supplies the size limit and expected signature.</param>
    /// <param name="content">Must be seekable (form files are); the position is reset to 0 for the caller.</param>
    public Result Inspect(MediaUploadPlan plan, Stream content)
    {
        // Length of the buffered stream, not the Content-Length header: the header is client-controlled.
        if (content.Length == 0)
            return Result.Failure(StorageErrors.EmptyFile);

        if (content.Length > plan.MaxSizeBytes)
            return Result.Failure(StorageErrors.FileTooLarge);

        Span<byte> header = stackalloc byte[StorageLimits.HeaderProbeBytes];
        content.Position = 0;
        var read = content.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        content.Position = 0;

        return plan.Type.MatchesHeader(header[..read])
            ? Result.Success()
            : Result.Failure(StorageErrors.ContentMismatch);
    }
}
