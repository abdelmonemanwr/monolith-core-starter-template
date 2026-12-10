namespace Monolith.Application.Abstractions.Localization;

/// <summary>
/// Translates a stable message key (normally an error code) into the current request's language.
/// The culture comes from <see cref="System.Globalization.CultureInfo.CurrentUICulture"/>, which the Api sets per request,
/// so implementations are safe as singletons and Application code never passes cultures around.
/// </summary>
public interface IMessageLocalizer
{
    /// <param name="key">Resource key, e.g. <c>general.not_found</c>.</param>
    /// <param name="fallback">Returned as-is (no argument formatting) when the key has no entry in any culture.</param>
    /// <param name="arguments">Positional values for <c>{0}</c>, <c>{1}</c>... in the localized template.</param>
    string Localize(string key, string fallback, IReadOnlyList<string>? arguments = null);
}
