using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Results;

namespace Monolith.Infrastructure.Storage;

/// <summary>
/// Local-disk <see cref="IFileStorageService"/>. Layout: <c>{root}/{category}/{yyyy}/{MM}/{generatedName}</c>
/// (UTC date, so folders stay small and the layout does not depend on the server's zone).
/// Every path that reaches the disk is resolved and checked to stay inside the root.
/// </summary>
internal sealed class LocalFileStorageService : IFileStorageService
{
    private const char UrlSeparator = '/';
    private const int BufferSize = 81920;

    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly IDateTimeProvider _clock;
    private readonly string _root;
    private readonly string _rootWithSeparator;
    private readonly string _requestPath;

    public LocalFileStorageService(IOptions<StorageSettings> options, IHostEnvironment environment, IDateTimeProvider clock)
    {
        _clock = clock;

        var local = options.Value.Local;
        _root = Path.TrimEndingDirectorySeparator(local.ResolveRootPath(environment.ContentRootPath));
        _rootWithSeparator = _root + Path.DirectorySeparatorChar;
        _requestPath = local.RequestPath;

        Directory.CreateDirectory(_root);
    }

    public async Task<Result<StoredFile>> SaveAsync(FileSaveRequest request, CancellationToken cancellationToken)
    {
        // Defence in depth: the policy generates this name, but a different caller must not be able to inject a path.
        if (Path.GetFileName(request.StoredFileName) != request.StoredFileName)
            return Result.Failure<StoredFile>(StorageErrors.InvalidPath);

        var now = _clock.UtcNow;
        var relativePath = string.Join(UrlSeparator,
            request.Category.ToString().ToLowerInvariant(), now.Year.ToString("D4"), now.Month.ToString("D2"), request.StoredFileName);

        if (!TryResolve(relativePath, out var fullPath))
            return Result.Failure<StoredFile>(StorageErrors.InvalidPath);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        long size;
        try
        {
            // CreateNew: never overwrite an existing file, even on a name collision.
            await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous))
            {
                await request.Content.CopyToAsync(target, BufferSize, cancellationToken);
            }

            size = new FileInfo(fullPath).Length;
        }
        catch
        {
            TryDelete(fullPath); // never leave a half-written file behind (cancelled upload, full disk)
            throw;
        }

        return new StoredFile(relativePath, GetPublicUrl(relativePath), request.ContentType, size, request.Category);
    }

    public Task<Result<Stream>> OpenReadAsync(string relativePath, CancellationToken cancellationToken)
    {
        if (!TryResolve(relativePath, out var fullPath))
            return Task.FromResult(Result.Failure<Stream>(StorageErrors.InvalidPath));

        if (!File.Exists(fullPath))
            return Task.FromResult(Result.Failure<Stream>(StorageErrors.FileNotFound));

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(Result.Success(stream));
    }

    public Task<Result> DeleteAsync(string relativePath, CancellationToken cancellationToken)
    {
        if (!TryResolve(relativePath, out var fullPath))
            return Task.FromResult(Result.Failure(StorageErrors.InvalidPath));

        if (!File.Exists(fullPath))
            return Task.FromResult(Result.Failure(StorageErrors.FileNotFound));

        File.Delete(fullPath);
        return Task.FromResult(Result.Success());
    }

    public string GetPublicUrl(string relativePath) =>
        _requestPath + UrlSeparator + string.Join(UrlSeparator, relativePath.Split(UrlSeparator).Select(Uri.EscapeDataString));

    /// <summary>Resolves to a full path and proves it is inside the root (blocks "..", absolute paths and mixed separators).</summary>
    private bool TryResolve(string relativePath, out string fullPath)
    {
        fullPath = string.Empty;

        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains('\0') || Path.IsPathRooted(relativePath))
            return false;

        var candidate = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!candidate.StartsWith(_rootWithSeparator, PathComparison))
            return false;

        fullPath = candidate;
        return true;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Best-effort cleanup; the original exception is the one worth surfacing.
        }
    }
}
