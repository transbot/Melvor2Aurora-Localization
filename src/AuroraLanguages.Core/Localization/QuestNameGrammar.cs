using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using GamesByMalcs.Melvor2.Entities.Quests;
using Godot;

namespace AuroraLanguages.Core;

/// <summary>
/// Choose the particle or case suffix next to a character token. The native
/// dialogue code still owns name substitution. No player name is added to
/// a catalogue, a save file or a log by this service.
/// </summary>
internal sealed class QuestNameGrammar
{
    private const string Player = "[Player Name]";
    private const string Companion = "[Companion Name]";
    private const string Token = @"(?<name>\[(?:Player|Companion) Name\])";
    private static readonly Regex Korean = new(Token +
        @"(?<case>이\(가\)|은\(는\)|을\(를\)|와\(과\)|과\(와\)|[이가은는을를과와])(?![가-힣])");
    private static readonly Regex Turkish = new(Token +
        @"(?<quote>['’])(?<case>n?[ıiuü]n|y?[ıiuüae]|[dt][ae]n)(?!\p{L})");

    private readonly List<(Translation Resource, string Key, string Template, Regex Rule)> _lines = new();
    private QuestsComponent? _quests;

    internal void Register(Translation translation)
    {
        Regex? rule = translation.Locale switch { "ko_KR" => Korean, "tr_TR" => Turkish, _ => null };
        if (rule == null) return;
        foreach (string key in translation.GetMessageList())
        {
            if (!key.Contains(Player, StringComparison.Ordinal) && !key.Contains(Companion, StringComparison.Ordinal))
                continue;
            string text = translation.GetMessage(key);
            if (rule.IsMatch(text)) _lines.Add((translation, key, text, rule));
        }
    }

    internal void Bind(QuestsComponent? quests)
    {
        if (ReferenceEquals(quests, _quests) || _lines.Count == 0) return;
        if (_quests != null)
        {
            _quests.CharacterNameChanged -= Refresh;
            _quests.CompanionNameChanged -= Refresh;
            _quests.CustomNPCEdited -= Refresh;
        }
        _quests = quests;
        if (_quests != null)
        {
            _quests.CharacterNameChanged += Refresh;
            _quests.CompanionNameChanged += Refresh;
            _quests.CustomNPCEdited += Refresh;
        }
        Refresh(null, EventArgs.Empty);
    }

    private void Refresh(object? sender, EventArgs args)
    {
        // Always restart from the untranslated tokens, including when changing saves.
        string? player = _quests?.CharacterName;
        string? companion = _quests?.CompanionName;
        if (_quests != null)
        {
            foreach (var pair in _quests.CustomNPCs)
                if (pair.Key.TemplateString == Companion) companion = pair.Value.CustomName ?? companion;
        }
        foreach (var (resource, key, template, rule) in _lines)
        {
            string text = _quests == null ? template : rule.Replace(template, match =>
            {
                string token = match.Groups["name"].Value;
                string? name = (token == Player ? player : companion)?.TrimEnd();
                if (string.IsNullOrEmpty(name)) return match.Value;
                string form = match.Groups["case"].Value;
                string? ending = rule == Korean ? Particle(name, form[0]) : Suffix(name, form);
                return ending == null ? match.Value : token + match.Groups["quote"].Value + ending;
            });
            if (resource.GetMessage(key).ToString() != text) resource.AddMessage(key, text);
        }
    }

    // Hangul syllables encode the final consonant in the last of 28 positions.
    private static string? Particle(string name, char marker)
    {
        char last = char.ToLowerInvariant(name[^1]);
        bool? final = last switch
        {
            >= '가' and <= '힣' => (last - '가') % 28 != 0,
            >= '0' and <= '9' => "013678".Contains(last),
            >= 'a' and <= 'z' => last is 'l' or 'm' or 'n' || name.EndsWith("ng", StringComparison.OrdinalIgnoreCase),
            _ => null
        };
        if (final == null) return null;
        return marker switch
        {
            '이' or '가' => final.Value ? "이" : "가",
            '은' or '는' => final.Value ? "은" : "는",
            '을' or '를' => final.Value ? "을" : "를",
            '와' or '과' => final.Value ? "과" : "와",
            _ => null
        };
    }

    // Turkish uses four-way harmony in the accusative and genitive, and
    // two-way harmony in the dative and ablative. Keep foreign spellings intact.
    private static string? Suffix(string name, string form)
    {
        const string vowels = "aıeiouöü";
        string lower = name.Replace('I', 'ı').Replace('İ', 'i').ToLowerInvariant();
        int index = lower.AsSpan().LastIndexOfAny(vowels);
        if (index < 0 || !"abcçdefgğhıijklmnoöprsştuüvyz".Contains(lower[^1])) return null;
        bool endsInVowel = index == lower.Length - 1;
        char vowel = lower[index];
        string high = vowel switch { 'a' or 'ı' => "ı", 'e' or 'i' => "i", 'o' or 'u' => "u", _ => "ü" };
        string low = vowel is 'a' or 'ı' or 'o' or 'u' ? "a" : "e";
        if (form[0] is 'd' or 't') return ("çfhkpsşt".Contains(lower[^1]) ? "t" : "d") + low + "n";
        if (form.EndsWith('n')) return (endsInVowel ? "n" : "") + high + "n";
        return (endsInVowel ? "y" : "") + (form[^1] is 'a' or 'e' ? low : high);
    }
}
