using Monolith.Domain.Results;

namespace Monolith.Application.Common.Validation;

/// <summary>Shared "required + max length" check so every validator reports the same codes and arguments.</summary>
public static class TextRules
{
    public static void Check(List<ErrorDetail> errors, string field, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            errors.Add(ErrorDetail.Required(field));
        else if (value.Length > maxLength)
            errors.Add(ErrorDetail.MaxLength(field, maxLength));
    }
}
