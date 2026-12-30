using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AuroraLanguages.Core;

/// <summary>Native names are used even when the current UI language is unreadable to the player.</summary>
internal sealed record Language(string Code)
{
    internal string Name => InterfaceSheet.Languages[Code]["language.self"];

    internal static IReadOnlyList<Language> All { get; } = Array.AsReadOnly(new Language[]
    {
        new("zh_CN"),
        new("zh_TW"),
        new("en_GB"),
        new("fr_FR"),
        new("it_IT"),
        new("de_DE"),
        new("es_ES"),
        new("ja_JP"),
        new("ko_KR"),
        new("pt_PT"),
        new("pt_BR"),
        new("ru_RU"),
        new("tr_TR")
    });

    internal static IEnumerable<Language> Supplements => All.Skip(3);
    internal static Language? Find(string code) =>
        All.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

    internal int PluralCount => Code switch
    {
        "ja_JP" or "ko_KR" or "tr_TR" => 1,
        "ru_RU" => 3,
        _ => 2
    };

    internal string PluralRule => Code switch
    {
        "ja_JP" or "ko_KR" or "tr_TR" => "0",
        "fr_FR" or "pt_BR" => "(n > 1)",
        "ru_RU" => "(n%10==1 && n%100!=11 ? 0 : n%10>=2 && n%10<=4 && (n%100<10 || n%100>=20) ? 1 : 2)",
        _ => "(n != 1)"
    };

    // Game catalogues only need to live until Godot has registered them.
    internal Dictionary<string, string[]> ReadGameText()
    {
        using Stream? stream = typeof(Language).Assembly.GetManifestResourceStream($"Aurora.{Code}.game.json");
        return stream == null ? new() : JsonSerializer.Deserialize<Dictionary<string, string[]>>(stream) ?? new();
    }
}
