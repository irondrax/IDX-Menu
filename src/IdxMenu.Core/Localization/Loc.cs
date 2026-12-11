using System.Globalization;
using System.Resources;

namespace IdxMenu.Core.Localization;

/// <summary>
/// Access to the localized UI strings (Strings.resx = English, Strings.de.resx = German).
/// The culture can be switched at runtime; listeners of <see cref="CultureChanged"/> refresh their texts.
/// </summary>
public static class Loc
{
    private static readonly ResourceManager Resources =
        new("IdxMenu.Core.Localization.Strings", typeof(Loc).Assembly);

    private static CultureInfo _culture = PickCulture("auto");

    public static event EventHandler? CultureChanged;

    public static CultureInfo Culture => _culture;

    public static readonly IReadOnlyList<string> SupportedLanguages = ["auto", "de", "en"];

    /// <summary>Sets the UI language: "auto" (follow Windows), "de" or "en".</summary>
    public static void SetLanguage(string language)
    {
        var culture = PickCulture(language);
        if (Equals(culture, _culture)) return;
        _culture = culture;
        CultureChanged?.Invoke(null, EventArgs.Empty);
    }

    internal static CultureInfo PickCulture(string? language)
    {
        if (string.Equals(language, "de", StringComparison.OrdinalIgnoreCase)) return CultureInfo.GetCultureInfo("de");
        if (string.Equals(language, "en", StringComparison.OrdinalIgnoreCase)) return CultureInfo.GetCultureInfo("en");
        var ui = CultureInfo.CurrentUICulture;
        return ui.TwoLetterISOLanguageName == "de" ? CultureInfo.GetCultureInfo("de") : CultureInfo.GetCultureInfo("en");
    }

    /// <summary>Returns the localized string or "[key]" if it is missing (makes gaps visible).</summary>
    public static string Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        return Resources.GetString(key, _culture) ?? $"[{key}]";
    }

    public static string Format(string key, params object?[] args) =>
        string.Format(_culture, Get(key), args);

    /// <summary>All strings defined for exactly <paramref name="culture"/> (no fallback). Used by tests.</summary>
    internal static IReadOnlyDictionary<string, string> All(CultureInfo culture)
    {
        var set = Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        var result = new Dictionary<string, string>();
        if (set is null) return result;
        foreach (System.Collections.DictionaryEntry entry in set)
            if (entry.Value is string value) result[(string)entry.Key] = value;
        return result;
    }

    /// <summary>True when the key exists in the neutral (English) resources.</summary>
    public static bool Exists(string key) => Resources.GetString(key, CultureInfo.InvariantCulture) is not null;
}
