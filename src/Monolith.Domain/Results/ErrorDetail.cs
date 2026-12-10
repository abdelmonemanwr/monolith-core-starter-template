using System.Globalization;
using Monolith.Domain.Constants;

namespace Monolith.Domain.Results;

/// <summary>One field-level problem inside a validation <see cref="Error"/>.</summary>
/// <param name="Field">Offending property name (PascalCase here; camel-cased at the transport boundary). Empty for request-level problems.</param>
/// <param name="Code">Stable code; also the localization key.</param>
/// <param name="Description">Default (non-localized) text, used when no localized template exists for <paramref name="Code"/>.</param>
/// <param name="Arguments">Positional values for the localized template (<c>{0}</c>, <c>{1}</c>...), kept as strings so the Domain stays culture-neutral.</param>
public sealed record ErrorDetail(
    string Field,
    string Code,
    string Description,
    IReadOnlyList<string>? Arguments = null)
{
    public static ErrorDetail Required(string field) =>
        new(field, ErrorCodes.Validation.Required, $"'{field}' is required.", [field]);

    public static ErrorDetail MaxLength(string field, int max) =>
        new(field, ErrorCodes.Validation.MaxLength, $"'{field}' must be at most {max} characters.",
            [field, max.ToString(CultureInfo.InvariantCulture)]);
}
