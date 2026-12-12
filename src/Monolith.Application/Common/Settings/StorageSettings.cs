using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Common.Constants;
using Monolith.Domain.Enums;

namespace Monolith.Application.Common.Settings;

/// <summary>Bound from <c>Storage</c>.</summary>
public sealed class StorageSettings
{
    public LocalStorageSettings Local { get; set; } = new();

    // No default entries (binder appends); IsValid demands one rule per MediaCategory so a new category cannot ship unconfigured.
    public Dictionary<MediaCategory, MediaCategoryRule> Categories { get; set; } = [];

    public static bool IsValid(StorageSettings settings) =>
        settings.Local.IsValid()
        && Enum.GetValues<MediaCategory>().All(c => settings.Categories.TryGetValue(c, out var rule) && rule.IsValid());
}

public sealed class LocalStorageSettings
{
    /// <summary>Relative paths resolve against the content root, so the default lands next to the app, not in the working directory.</summary>
    public string RootPath { get; set; } = "storage";

    /// <summary>URL prefix under which the static file middleware serves the root, e.g. <c>/media</c>.</summary>
    public string RequestPath { get; set; } = "/media";

    public int CacheSeconds { get; set; } = 3600;

    public string ResolveRootPath(string contentRootPath) => Path.GetFullPath(RootPath, contentRootPath);

    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(RootPath)
        && RequestPath.Length > 1 && RequestPath[0] == '/' && !RequestPath.EndsWith('/')
        && CacheSeconds >= 0;
}

public sealed class MediaCategoryRule
{
    public long MaxSizeBytes { get; set; }

    /// <summary>Lower-case with leading dot (<c>.png</c>). Every entry must be a type in <see cref="KnownFileTypes"/>, so each has a content signature to verify.</summary>
    public string[] AllowedExtensions { get; set; } = [];

    public bool IsValid() =>
        MaxSizeBytes is > 0 and <= StorageLimits.MaxRequestBodyBytes
        && AllowedExtensions.Length > 0
        && AllowedExtensions.All(e => KnownFileTypes.TryGet(e, out _));
}
