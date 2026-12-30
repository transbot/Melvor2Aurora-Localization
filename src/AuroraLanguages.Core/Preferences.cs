using System;
using System.IO;
using System.Text.Json;
using Godot;

namespace AuroraLanguages.Core;

internal sealed class Preferences(Action<string> log)
{
    internal sealed class Options
    {
        public bool PlainPrompts { get; set; }
        public string? LastSupplementalLanguage { get; set; }
    }

    public string RootDir { get; } = Path.Combine(OS.GetUserDataDir(), "mods", "aurora_languages");
    private string FileName => Path.Combine(RootDir, "settings.json");
    internal Options Global { get; private set; } = new();

    internal void Load()
    {
        try
        {
            if (File.Exists(FileName))
                Global = JsonSerializer.Deserialize<Options>(File.ReadAllText(FileName)) ?? new();
        }
        catch (Exception ex) { log($"Settings unavailable: {ex.Message}"); }
    }

    internal void SaveGlobal()
    {
        try
        {
            Directory.CreateDirectory(RootDir);
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(Global));
            File.Move(FileName + ".tmp", FileName, true);
        }
        catch (Exception ex) { log($"Could not save language preferences: {ex.Message}"); }
    }
}
