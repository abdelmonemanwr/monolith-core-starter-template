using Monolith.Domain.Constants;
using Monolith.Domain.Enums;
using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Storage;

/// <param name="Content">Already validated by <c>MediaUploadPolicy</c>; the implementation only persists it.</param>
/// <param name="Category">Media category; selects the storage folder.</param>
/// <param name="StoredFileName">Server-generated name (never derived from the client's file name), so no client text reaches a path.</param>
/// <param name="ContentType">Verified content type (from the known-file-types map, not the client's header).</param>
public sealed record FileSaveRequest(Stream Content, MediaCategory Category, string StoredFileName, string ContentType);

/// <param name="RelativePath">Provider-relative key with '/' separators; persist this, not the URL, so the host/CDN can change.</param>
/// <param name="Url">Where the file is currently served from.</param>
/// <param name="ContentType">Verified content type of the stored file.</param>
/// <param name="SizeBytes">Size on disk in bytes.</param>
/// <param name="Category">Media category the file was stored under.</param>
public sealed record StoredFile(string RelativePath, string Url, string ContentType, long SizeBytes, MediaCategory Category);

/// <summary>
/// Where uploaded files live. Local disk ships first; an S3/Azure Blob implementation replaces it by implementing
/// this interface and swapping the registration. Callers must run <c>MediaUploadPolicy</c> before <see cref="SaveAsync"/>.
/// </summary>
public interface IFileStorageService
{
    Task<Result<StoredFile>> SaveAsync(FileSaveRequest request, CancellationToken cancellationToken);

    /// <summary>For authenticated downloads of files that must not be publicly served.</summary>
    Task<Result<Stream>> OpenReadAsync(string relativePath, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(string relativePath, CancellationToken cancellationToken);

    string GetPublicUrl(string relativePath);
}

public static class StorageErrors
{
    public static readonly Error EmptyFile =
        Error.Validation(ErrorCodes.Storage.EmptyFile, "The uploaded file is empty.");

    public static readonly Error FileTooLarge =
        Error.Validation(ErrorCodes.Storage.FileTooLarge, "The uploaded file exceeds the maximum allowed size.");

    public static readonly Error ExtensionNotAllowed =
        Error.Validation(ErrorCodes.Storage.ExtensionNotAllowed, "This file type is not allowed.");

    public static readonly Error ContentTypeMismatch =
        Error.Validation(ErrorCodes.Storage.ContentTypeMismatch, "The declared content type does not match the file extension.");

    public static readonly Error ContentMismatch =
        Error.Validation(ErrorCodes.Storage.ContentMismatch, "The file content does not match its declared type.");

    public static readonly Error FileNotFound =
        Error.NotFound(ErrorCodes.Storage.FileNotFound, "The requested file was not found.");

    public static readonly Error InvalidPath =
        Error.Validation(ErrorCodes.Storage.InvalidPath, "The file path is invalid.");
}
