using System.Globalization;
using System.Resources;
using Monolith.Application.Abstractions.Localization;

namespace Monolith.Infrastructure.Localization;

/// <summary>
/// .resx-backed localizer (<c>Resources/Messages.resx</c> = English, <c>Messages.ar.resx</c> = Arabic). ResourceManager
/// already walks the culture fallback chain (ar-EG -> ar -> neutral), so unsupported cultures degrade to English.
/// To add a language, drop a <c>Messages.{culture}.resx</c> next to the others; no code change.
/// </summary>
internal sealed class ResourceMessageLocalizer : IMessageLocalizer
{
    // Must equal RootNamespace + folder path + file name; the only literal needed to address the embedded resources.
    private const string ResourceBaseName = "Monolith.Infrastructure.Localization.Resources.Messages";

    private static readonly ResourceManager Resources = new(ResourceBaseName, typeof(ResourceMessageLocalizer).Assembly);

    public string Localize(string key, string fallback, IReadOnlyList<string>? arguments = null)
    {
        var culture = CultureInfo.CurrentUICulture;
        var template = Resources.GetString(key, culture);

        if (template is null)
            return fallback;

        if (arguments is not { Count: > 0 })
            return template;

        try
        {
            return string.Format(culture, template, [.. arguments]);
        }
        catch (FormatException)
        {
            // A bad translation must never turn into a 500 while reporting another error.
            return template;
        }
    }
}
