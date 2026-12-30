using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Settings;

namespace AuroraLanguages.Core;

public sealed class Entry
{
    private static int started;
    // Bundles that include both the language catalogue and the larger UI sheet own localization.
    private static bool Bundled(Assembly assembly)
    {
        if (assembly.IsDynamic || assembly == typeof(Entry).Assembly) return false;
        try
        {
            var resources = assembly.GetManifestResourceNames();
            return resources.Contains("Aurora.Chinese.tsv") && resources.Contains("Aurora.Interface.tsv")
                && resources.Contains("Aurora.ko_KR.game.json")
                && assembly.GetName().Name != typeof(Entry).Assembly.GetName().Name;
        }
        catch (NotSupportedException) { return false; }
    }

    public static void OnStandaloneLoad() => Initialize(Console.WriteLine);

    public static void Initialize(Action<string> log)
    {
        if (Interlocked.Exchange(ref started, 1) != 0) return;
        _ = WaitForTree(log);
    }

    private static async Task WaitForTree(Action<string> log)
    {
        for (int i = 0; i < 600; i++)
        {
            if (Engine.GetMainLoop() is SceneTree tree)
            {
                Callable.From(() =>
                {
                    try
                    {
                        // The full entry may still be waiting for its deferred startup.
                        if (AppDomain.CurrentDomain.GetAssemblies().Any(Bundled)) return;
                        new LanguageHost(tree, log).Start();
                    }
                    catch (Exception ex) { log($"Language startup failed: {ex}"); }
                }).CallDeferred();
                return;
            }
            await Task.Delay(50).ConfigureAwait(false);
        }
        log("Language startup timed out.");
    }

    private sealed class LanguageHost(SceneTree tree, Action<string> log)
    {
        private readonly Preferences settings = new(log);
        private readonly PlainPrompts plain = new();
        private GameLanguages? languages;
        private Main? main;
        private object? state;
        private PropertyInfo? gameProperty;
        private string locale = "";
        private bool stopped;
        private const string Group = "aurora_language_options";

        internal void Start()
        {
            AppDomain.CurrentDomain.AssemblyLoad += CheckOwner;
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

        private void CheckOwner(object? sender, AssemblyLoadEventArgs args)
        {
            if (!Bundled(args.LoadedAssembly)) return;
            // AssemblyLoad precedes the other entry's deferred initialization.
            Callable.From(Release).CallDeferred();
        }

        private void Release()
        {
            if (stopped) return;
            stopped = true;
            AppDomain.CurrentDomain.AssemblyLoad -= CheckOwner;
            tree.NodeAdded -= Observe;
            tree.ProcessFrame -= Refresh;
            plain.Configure(tree, false);
            languages?.Release();
            foreach (var node in tree.GetNodesInGroup(Group)) node.QueueFree();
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
                gameProperty = state?.GetType().GetProperty("Game",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }
            var game = gameProperty?.GetValue(state) as Game;
            languages.Names.Bind(game?.IsSaveLoaded == true ? game.Quests?.Quests : null);
        }
    }
}
