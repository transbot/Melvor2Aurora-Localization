using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AuroraLanguages.Core;

internal static class TextCatalog
{
    private const string LangZhCn = "zh_CN";
    private const string LangZhTw = "zh_TW";
    private const string LangEnGb = "en_GB";
    private static string s_resolvedLanguage = LangEnGb;
    private static FrozenDictionary<string, string> English => InterfaceSheet.Languages[LangEnGb];

    internal static void UpdateHostLocale(string locale) => s_resolvedLanguage = ResolveLanguage(locale);

    internal static string ResolveLanguage(string? hostLocale)
    {
        if (string.IsNullOrWhiteSpace(hostLocale)) return LangEnGb;

        string[] parts = hostLocale.Trim().ToLowerInvariant().Replace('-', '_').Split('_');
        if (parts[0] == "zh")
            return parts.Any(p => p is "hant" or "tw" or "hk" or "mo") ? LangZhTw : LangZhCn;
        if (parts[0] == "pt")
            return parts.Contains("br") ? "pt_BR" : "pt_PT";
        return Language.All.FirstOrDefault(l =>
            l.Code.StartsWith(parts[0] + "_", StringComparison.Ordinal))?.Code ?? LangEnGb;
    }

    public static string T(string key, params object[] args) => TForLanguage(s_resolvedLanguage, key, args);

    public static string TForLanguage(string lang, string key, params object[] args)
    {
        if (!TryGetRawTemplate(lang, key, out string? template) && !English.TryGetValue(key, out template))
            return $"[[{key}]]";
        if (args == null || args.Length == 0) return template;
        var culture =
            Language.Find(lang) is { } known ? CultureInfo.GetCultureInfo(known.Code.Replace('_', '-')) :
            CultureInfo.InvariantCulture;
        return string.Format(culture, template, args);
    }

    public static bool TryGetRawTemplate(string lang, string key, out string template)
    {
        var labels = InterfaceSheet.Languages.TryGetValue(lang, out var localized) ? localized : English;
        return labels.TryGetValue(key, out template!);
    }
}
