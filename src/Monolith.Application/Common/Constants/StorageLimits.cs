namespace Monolith.Application.Common.Constants;

public static class StorageLimits
{
    /// <summary>
    /// Hard ceiling for any upload request body. Used for <c>[RequestSizeLimit]</c> and the multipart limit (attributes
    /// need a compile-time constant); per-category limits in configuration must be at or below it.
    /// </summary>
    public const long MaxRequestBodyBytes = 12 * 1024 * 1024;

    public const int FileNameMaxLength = 255;
    public const int ContentTypeMaxLength = 255;

    /// <summary>Bytes read from the start of a file for signature (magic number) checks; the longest signature needs 12.</summary>
    public const int HeaderProbeBytes = 16;
}
