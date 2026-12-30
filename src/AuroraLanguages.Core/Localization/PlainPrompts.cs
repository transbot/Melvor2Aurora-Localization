using System;
using System.Collections.Generic;
using GamesByMalcs.Melvor2.CustomControls;
using GamesByMalcs.Melvor2.Entities.Ranching;
using Godot;

namespace AuroraLanguages.Core;

/// <summary>Opt-in, reversible wording for game UI. Does not change combat rolls or ranch state.</summary>
internal sealed class PlainPrompts
{
    private const string Group = "aurora_plain_prompts";
    private const string Hidden = "aurora_hidden_thought";
    private const string Warning = "Aurora.AnimalRemovalWarning";
    private readonly List<(Translation Pack, string Key, string Old, string Value)> _changes = new();
    private bool _enabled;

    // These are the nine possible strings in CombatDamageDealtView.SetMiss.
    // An actual hit for zero damage still goes through SetDamageDealt.
    private static readonly string[] Misses =
    {
        "Miss", "Missed lol", "Good aim", "Skill issue", "BIG HIT! (lol jk miss)",
        "Still waiting for a hit", "Another miss", "Have you tried not missing?", "Not a hit"
    };

    internal void Configure(SceneTree tree, bool enabled)
    {
        if (_enabled == enabled) return;
        _enabled = enabled;
        if (enabled)
        {
            tree.SetMeta(Group, true);
            foreach (string code in TranslationServer.GetLoadedLocales())
            {
                string language = TextCatalog.ResolveLanguage(code);
                if (!language.StartsWith(code.Split('_')[0] + "_", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var pack in TranslationServer.FindTranslations(code, exact: true))
                    Apply(pack, language);
            }
        }
        else
        {
            tree.RemoveMeta(Group);
            foreach (var (pack, key, previous, value) in _changes)
            {
                // Leave any subsequent changes made by another add-on alone.
                if (!GodotObject.IsInstanceValid(pack) || pack.GetMessage(key).ToString() != value) continue;
                if (previous.Length == 0) pack.EraseMessage(key);
                else pack.AddMessage(key, previous);
            }
            _changes.Clear();
        }
        foreach (var node in tree.GetNodesInGroup(Group)) Refresh(node);
        tree.Root.PropagateNotification((int)Node.NotificationTranslationChanged);
    }

    private void Apply(Translation pack, string language)
    {
        string Text(string key, params object[] args) => TextCatalog.TForLanguage(language, key, args);
        void Replace(string key, string value)
        {
            string original = pack.GetMessage(key);
            // An untranslated or fuzzy gettext entry may fall back straight
            // to its English ID. Erase it again on restore, including "Yeeted".
            if (original == value) return;
            _changes.Add((pack, key, original, value));
            pack.AddMessage(key, value);
        }

        foreach (var phrase in Misses) Replace(phrase, Text("plain.miss"));
        Replace("Nothing lol", Text("plain.none"));
        Replace("Hold to Yeet Animal", Text("plain.hold_animal"));
        Replace("Yeet Animal", Text("plain.remove_animal"));
        Replace(Warning, Text("plain.animal_warning"));
        Replace("Yeet", Text("plain.remove"));
        Replace("Yeet Obstacle", Text("plain.obstacle"));
        Replace("Yeeted", Text("plain.removed"));
        Replace("Animals Yeeted", Text("plain.removed_count"));
        Replace("Animals yeeted in {0.Entity.DisplayName}", "{0.Entity.DisplayName} · " + Text("plain.removed_count"));
        Replace("Yeet {0:F0} / {1:F0} animals in {2.DisplayName}",
            Text("plain.remove_goal", "{2.DisplayName}", "{0:F0}", "{1:F0}"));
        Replace("Yeet {Current:F0} / {Max:F1} {AnimalName} in {EntityName}",
            Text("plain.remove_specific", "{EntityName}", "{AnimalName}", "{Current:F0}", "{Max:F1}"));
        Replace("You somehow learn a new form of Magic by simply looking at the stars and pretending to read them or something lol.",
            Text("plain.magic"));
        // Apply runs for every catalogue, not just the currently visible one.
        // Use its own short unit so the label matches the native countdown.
        string seconds = pack.GetMessage("{0}s");
        Replace("69s (lol)", seconds.Contains("{0}", StringComparison.Ordinal)
            ? seconds.Replace("{0}", "69") : "69s");
    }

    internal static void Watch(Node view)
    {
        if (view.IsInGroup(Group)) return;
        view.AddToGroup(Group);
        void Bind()
        {
            if (view is MovingAnimalSprite &&
                view.GetNodeOrNull<AnimationPlayer>("ThinkAboutAnimation") is { } animation)
            {
                // The game sets the texture before it starts the animation. Keep
                // its choice, animation, timer and RNG untouched.
                void OnAnimation(StringName name) => Refresh(view);
                animation.AnimationStarted += OnAnimation;
                GameTextPatches.OnRelease(animation, () => animation.AnimationStarted -= OnAnimation);
            }
            Refresh(view);
        }
        if (view.IsNodeReady()) Bind();
        else view.Ready += Bind;
        void OnEntered() => Refresh(view);
        view.TreeEntered += OnEntered;
        GameTextPatches.OnRelease(view, () =>
        {
            view.Ready -= Bind;
            view.TreeEntered -= OnEntered;
            if (view.IsInGroup(Group)) view.RemoveFromGroup(Group);
        });
    }

    private static void Refresh(Node view)
    {
        if (!GodotObject.IsInstanceValid(view) || !view.IsInsideTree()) return;
        bool plain = view.GetTree().HasMeta(Group);
        if (view is HoldForActionButton button)
        {
            if (plain && string.IsNullOrEmpty(button.TooltipText)) button.TooltipText = Warning;
            if (!plain && button.TooltipText == Warning) button.TooltipText = "";
            return;
        }
        var icon = view.GetNodeOrNull<TextureRect>("Sprite2D/ThoughtCloud/ThinkingAboutIcon");
        if (icon?.GetParent() is not Control cloud) return;
        // The inventory lemon and the standalone gag are different textures.
        bool joke = icon.Texture?.ResourcePath is "res://Assets/lemon.jpg" or
            "res://Assets/huhh.png" or "res://Assets/wideMalcs2.png" or "res://logo.svg";
        if (plain && joke && cloud.Visible)
        {
            cloud.SetMeta(Hidden, true);
            cloud.Hide();
        }
        else if ((!plain || !joke) && cloud.HasMeta(Hidden))
        {
            cloud.RemoveMeta(Hidden);
            cloud.Show();
        }
    }
}
