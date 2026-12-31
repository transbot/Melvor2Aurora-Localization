using System;
using Aurora.Shared;
using System.Reflection;
using System.Threading;
using Godot;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Settings;

[assembly: AssemblyMetadata("Aurora.Localization", "standalone-v1")]

namespace AuroraLanguages.Core;

public sealed class Entry
{
    private static int started;

    public static void OnStandaloneLoad() => Initialize(Console.WriteLine);

    public static void Initialize(Action<string> log)
    {
        if (Interlocked.Exchange(ref started, 1) != 0) return;
        // Let a bundled provider scheduled in this same startup batch claim the tree first.
        // A provider introduced later can still take over through the release callback.
        Callable.From(() => Callable.From(Attach).CallDeferred()).CallDeferred();
        void Attach()
        {
            try
            {
                if (Engine.GetMainLoop() is SceneTree tree)
                    new LanguageHost(tree, log).Start();
                else
                {
                    Interlocked.Exchange(ref started, 0);
                    log("Language startup skipped: no scene tree.");
                }
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref started, 0);
                log($"Language startup failed: {ex}");
            }
        }
    }

    private sealed class LanguageHost(SceneTree tree, Action<string> log)
    {
        private readonly Preferences settings = new(log);
        private readonly PlainPrompts plain = new();
        private GameLanguages? languages;
        private Main? main;
        private object? state;
        private Game? game;
        private LocalizationOwner? owner;
        private string locale = "";
        private bool stopped;
        private const string Group = "aurora_language_options";

        internal void Start()
        {
            owner = LocalizationOwner.Claim(tree.GetInstanceId(), typeof(Entry).Assembly, Release);
            if (owner == null)
            {
                Interlocked.Exchange(ref started, 0);
                log("Localization is already owned by another Aurora module.");
                return;
            }
            try
            {
                tree.Root.TreeExiting += Release;
                settings.Load();
                languages = GameLanguages.Install(tree, settings, log);
                GameTextPatches.Install(tree);
                UI.CategoryButtonCleanup.Install(tree);
                plain.Configure(tree, settings.Global.PlainPrompts);
                tree.NodeAdded += Observe;
                tree.ProcessFrame += Refresh;
                Visit(tree.Root);
                Refresh();
            }
            catch
            {
                Release();
                throw;
            }
        }

        private void Release()
        {
            if (stopped) return;
            stopped = true;
            tree.Root.TreeExiting -= Release;
            tree.NodeAdded -= Observe;
            tree.ProcessFrame -= Refresh;
            plain.Configure(tree, false);
            GameTextPatches.Release(tree);
            UI.CategoryButtonCleanup.Release(tree);
            languages?.Release();
            foreach (var node in tree.GetNodesInGroup(Group)) node.QueueFree();
            main = null;
            game = null;
            state = null;
            owner?.Dispose();
            owner = null;
            Interlocked.Exchange(ref started, 0);
        }

        private void Visit(Node node)
        {
            Observe(node);
            foreach (var child in node.GetChildren()) Visit(child);
        }

        private void Observe(Node node)
        {
            if (node is Main root) main = root;
            if (node is not LanguageSettingsView view) return;
            Callable.From(() =>
            {
                if (stopped || !GodotObject.IsInstanceValid(view) || !view.IsInsideTree()
                    || view.HasNode("AuroraPlain")) return;
                var button = new CheckButton
                {
                    Name = "AuroraPlain",
                    AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
                    ButtonPressed = settings.Global.PlainPrompts,
                    ClipText = true
                };
                LabelButton(button);
                button.Toggled += on =>
                {
                    if (stopped) return;
                    settings.Global.PlainPrompts = on;
                    plain.Configure(tree, on);
                    settings.SaveGlobal();
                    foreach (CheckButton other in tree.GetNodesInGroup(Group)) other.SetPressedNoSignal(on);
                };
                view.AddChild(button);
                button.AddToGroup(Group);
            }).CallDeferred();
        }

        private static void LabelButton(CheckButton button)
        {
            button.Text = TextCatalog.T("plain.toggle");
            button.TooltipText = button.Text + "\n" + TextCatalog.T("plain.help");
        }

        private void Refresh()
        {
            if (stopped) return;
            languages!.SyncSettings();
            string current = TranslationServer.GetLocale();
            if (locale != current)
            {
                locale = current;
                TextCatalog.UpdateHostLocale(locale);
                foreach (CheckButton button in tree.GetNodesInGroup(Group)) LabelButton(button);
            }
            object? next = GodotObject.IsInstanceValid(main) && main!.IsInsideTree() ? main.State : null;
            if (!ReferenceEquals(state, next))
            {
                state = next;
                game = state == null ? null : OptionalApi.Read<Game>(state, "Game");
            }
            languages.Names.Bind(game?.IsSaveLoaded == true ? game.Quests?.Quests : null);
        }
    }
}
