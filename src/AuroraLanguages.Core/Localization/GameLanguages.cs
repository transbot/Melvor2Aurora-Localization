using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aurora.Shared;
using System.Text;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Settings;
using GamesByMalcs.Melvor2.SetupMenus;
using Godot;
using SmartFormat.Extensions.Time.Utilities;

namespace AuroraLanguages.Core;

/// <summary>Register the game's additional locales on the main thread, before a character is opened.</summary>
internal sealed class GameLanguages
{
    private const string EnglishPo = "res://Locale/en_GB.po";
    private readonly Preferences _config;
    private readonly Action<string> _log;
    private readonly HashSet<string> _provided = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _addedNames = new();
    private readonly List<(Node Node, List<LanguageButtonView>? Buttons)> _addedButtons = new();
    private IDictionary<string,string>? _names;
    private UserSettings? _settings;
    internal QuestNameGrammar Names { get; } = new();

    private GameLanguages(Preferences config, Action<string> log)
    {
        _config = config;
        _log = log;
    }

    internal static GameLanguages Install(SceneTree tree, Preferences config, Action<string> log)
    {
        var service = new GameLanguages(config, log);
        try
        {
            service.Load(OptionalApi.Field<IDictionary<string,string>>(typeof(Locale), "s_languageNames"));
            service.RefreshMenus(tree.Root);
            service.SyncSettings();
        }
        catch (Exception error)
        {
            service.Release();
            log($"Game translations unavailable. Preserving installed languages. {error.Message}");
        }
        return service;
    }

    private void Load(IDictionary<string,string>? names)
    {
        if (!Godot.FileAccess.FileExists(EnglishPo))
        {
            _log($"Missing source catalogue {EnglishPo}");
            return;
        }
        var original = TranslationServer.GetLoadedLocales().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var messages = GameMessage.Parse(Godot.FileAccess.GetFileAsString(EnglishPo));
        // A custom display name is optional. The engine can still load and select the locale.
        _names = names is { IsReadOnly: false } ? names : null;
        var registeredTime = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var language in Language.Supplements)
        {
            string code = language.Code;
            string prefix = code[..2];
            // Official packs and packs from an earlier plugin are authoritative.
            if (original.Contains(code) || original.Contains(prefix)) continue;
            try
            {
                string content = GameMessage.CreateCatalogue(language, messages, language.ReadGameText(), out int count);
                if (count == 0) continue;
                Translation resource = LoadTranslation(code, content);
                if (resource.GetMessageCount() == 0 || resource.Locale != code)
                    throw new InvalidDataException($"Invalid translation resource '{resource.Locale}'");
                TranslationServer.AddTranslation(resource);
                _owned.Add(resource);
                _provided.Add(code);
                Names.Register(resource);
                if (_names?.TryAdd(code, language.Name) == true) _addedNames.Add(code, language.Name);
                _log($"Locale {code} matched {count}/{messages.Count} source messages");
                if (registeredTime.Add(prefix)) RegisterTime(language, resource);
            }
            catch (Exception error)
            {
                _log($"Language {code}: {error.Message}");
            }
        }
    }

    private Translation LoadTranslation(string code, string catalogue)
    {
        // Godot handles msgctxt and the gettext plural expression itself. Use a unique
        // temporary resource in the plugin directory and keep only the in-memory object.
        Directory.CreateDirectory(_config.RootDir);
        string path = Path.Combine(_config.RootDir, $"{code}-{Guid.NewGuid():N}.po");
        try
        {
            File.WriteAllText(path, catalogue, new UTF8Encoding(false));
            string resourcePath = ProjectSettings.LocalizePath(path.Replace('\\', '/'));
            return ResourceLoader.Load<Translation>(resourcePath, cacheMode: ResourceLoader.CacheMode.Ignore)
                ?? throw new InvalidDataException("Unable to load a runtime gettext catalogue");
        }
        finally
        {
            File.Delete(path);
        }
    }

    private readonly Dictionary<string, TimeTextInfo> _time = new();

    private void RegisterTime(Language language, Translation po)
    {
        // SmartFormat caches time labels at startup, before the overlay is attached.
        string[] Forms(string unit)
        {
            string singular = "{0} " + unit;
            return new[] { 1, 2, 5 }.Take(language.PluralCount)
                .Select(n => po.GetPluralMessage(singular, singular + "s", n).ToString()).ToArray();
        }
        string[] Short(string unit) => new[] { po.GetMessage("{0}" + unit).ToString() };
        var info = new TimeTextInfo
        {
            Ptxt_week = Forms("week"), Ptxt_day = Forms("day"), Ptxt_hour = Forms("hour"),
            Ptxt_minute = Forms("minute"), Ptxt_second = Forms("second"), Ptxt_millisecond = Forms("millisecond"),
            Ptxt_w = Short("w"), Ptxt_d = Short("d"), Ptxt_h = Short("h"),
            Ptxt_m = Short("m"), Ptxt_s = Short("s"), Ptxt_ms = Short("ms"),
            Ptxt_lessThan = po.GetMessage("less than {0}"),
            PluralRule = (value, length) =>
            {
                if (length < 2) return 0;
                if (language.PluralCount == 3)
                {
                    if (value % 10 == 1 && value % 100 != 11) return 0;
                    return value % 10 is >= 2 and <= 4 && value % 100 is < 10 or >= 20 ? 1 : 2;
                }
                return language.Code == "fr_FR" ? (value > 1 ? 1 : 0) : (value == 1 ? 0 : 1);
            }
        };
        var existing = OptionalApi.Field<IDictionary<string, TimeTextInfo>>(typeof(CommonLanguagesTimeTextInfo), "_customLanguage");
        if (existing == null || existing.ContainsKey(language.Code[..2])) return;
        CommonLanguagesTimeTextInfo.AddLanguage(language.Code[..2], info);
        _time.Add(language.Code[..2], info);
    }

    private void RefreshMenus(Node node)
    {
        // First-run setup uses a separate scene. Let its native factory attach the
        // LanguageSelected callback, retaining the original buttons and focus.
        if (node is LanguageSelectPanel setup && setup.IsNodeReady() &&
            OptionalApi.Read<VBoxContainer>(setup, "OptionsContainer")
                is VBoxContainer container)
        {
            var existing = container.GetChildren().OfType<Button>().Select(b => b.Language)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (_provided.Any(code => !existing.Contains(code)))
            {
                int originalCount = container.GetChildCount();
                bool complete = OptionalApi.Invoke(setup, "PopulateLanguageButtons");
                foreach (var button in container.GetChildren().Skip(originalCount).OfType<Button>())
                {
                    if (complete && existing.Add(button.Language))
                    {
                        _addedButtons.Add((button, null));
                        continue;
                    }
                    container.RemoveChild(button);
                    button.QueueFree();
                }
            }
        }

        // The native view normally builds its buttons in _Ready. Handle an already open menu too.
        if (node is LanguageSettingsView view && view.IsNodeReady())
        {
            if (OptionalApi.Read<VBoxContainer>(view, "OptionsContainer") is { } parent &&
                OptionalApi.Read<PackedScene>(view, "LanguageButtonScene") is { } scene &&
                OptionalApi.Read<List<LanguageButtonView>>(view, "LanguageButtons") is { } buttons)
            {
                foreach (string code in _provided)
                {
                    if (buttons.Any(b => b.Language == code)) continue;
                    var button = scene.Instantiate<LanguageButtonView>();
                    button.SetLocale(code);
                    parent.AddChild(button);
                    buttons.Add(button);
                    _addedButtons.Add((button, buttons));
                    if (OptionalApi.Read<UserSettings>(view, "Settings") is { } settings) button.Bind(settings);
                }
            }
        }
        foreach (Node child in node.GetChildren()) RefreshMenus(child);
    }

    internal void SyncSettings()
    {
        if (_provided.Count == 0 || !LocalSettingsManager.SettingsLoaded ||
            ReferenceEquals(_settings, LocalSettingsManager.User)) return;
        if (_settings != null) _settings.LanguageChanged -= LanguageChanged;
        _settings = LocalSettingsManager.User;
        // The base game resets a language it cannot yet see to en_GB on load.
        string? last = _config.Global.LastSupplementalLanguage;
        if (!string.IsNullOrEmpty(last) && _provided.Contains(last) &&
            (string.IsNullOrEmpty(_settings.Language) || _settings.Language == Locale.DefaultLocale))
            _settings.Language = last;
        _settings.LanguageChanged += LanguageChanged;
        Remember();
    }

    internal void Release()
    {
        if (_settings != null) _settings.LanguageChanged -= LanguageChanged;
        _settings = null;
        Names.Bind(null);
        foreach (var (node, buttons) in _addedButtons)
        {
            if (node is LanguageButtonView button) buttons?.Remove(button);
            if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion()) continue;
            node.GetParent()?.RemoveChild(node);
            node.QueueFree();
        }
        _addedButtons.Clear();
        if (_names != null)
            foreach (var (code, text) in _addedNames)
                if (_names.TryGetValue(code, out var currentName) && currentName == text) _names.Remove(code);
        _addedNames.Clear();
        _names = null;
        string active = TranslationServer.GetLocale();
        foreach (var resource in _owned) TranslationServer.RemoveTranslation(resource);
        _owned.Clear();
        // Do not write UserSettings or the saved preference on shutdown or during a handover.
        if (_provided.Contains(active) && !TranslationServer.FindTranslations(active, exact: true).Any())
            TranslationServer.SetLocale(Locale.DefaultLocale);
        _provided.Clear();
        // This SmartFormat build has no public unregister. Never clear another mod's replacement.
        if (_time.Count > 0 &&
            OptionalApi.Field<IDictionary<string,TimeTextInfo>>(typeof(CommonLanguagesTimeTextInfo), "_customLanguage")
                is { } registered)
        {
            foreach (var (key, value) in _time)
                if (registered.TryGetValue(key, out var current) && ReferenceEquals(value, current))
                    registered.Remove(key);
        }
        _time.Clear();
    }

    private readonly List<Translation> _owned = new();

    private void LanguageChanged(object? sender, EventArgs e) => Remember();

    // TimeUnitText groups locales by the first two letters and stores only the
    // first Chinese catalogue. Refresh the regional spellings when the game
    // changes language. Keep the existing formatter and its plural rule.
    private static void SyncChineseTime(string locale)
    {
        if (locale != "zh" && !locale.StartsWith("zh_", StringComparison.OrdinalIgnoreCase)) return;
        var info = CommonLanguagesTimeTextInfo.GetTimeTextInfo("zh");
        var po = TranslationServer.FindTranslations(locale, exact: true).FirstOrDefault();
        if (info == null || po == null) return;

        string[] Forms(string unit, string[] fallback)
        {
            string key = "{0} " + unit;
            string text = po.GetPluralMessage(key, key + "s", 1);
            return string.IsNullOrEmpty(text) ? fallback : new[] { text, text };
        }
        string Text(string key, string fallback)
        {
            string text = po.GetMessage(key);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }
        info.Ptxt_hour = Forms("hour", info.Ptxt_hour);
        info.Ptxt_week = Forms("week", info.Ptxt_week);
        info.Ptxt_h = new[] { Text("{0}h", info.Ptxt_h[0]) };
        info.Ptxt_w = new[] { Text("{0}w", info.Ptxt_w[0]) };
        info.Ptxt_lessThan = Text("less than {0}", info.Ptxt_lessThan);
    }

    private void Remember()
    {
        string? code = _settings?.Language;
        if (code == null || !_provided.Contains(code)) code = null;
        if (_config.Global.LastSupplementalLanguage != code)
        {
            _config.Global.LastSupplementalLanguage = code;
            _config.SaveGlobal();
        }
        string locale = TranslationServer.GetLocale();
        SyncChineseTime(locale);
        TextCatalog.UpdateHostLocale(locale);
    }
}
