namespace Monolith.Domain.Enums;

/// <summary>
/// What an upload is for. Drives the validation rules (extensions, max size) and the storage folder.
/// Values start at 1 so an omitted form field (0) is never a valid category.
/// </summary>
public enum MediaCategory
{
    Image = 1,
    Document = 2
}
