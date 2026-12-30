using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Settings;
using Godot;

namespace AuroraLanguages.Core;

/// <summary>The game stores generated tab captions as ordinary player text. Only change what is drawn.</summary>
internal static class BankTabLabels
{
    private const string Hook = "aurora_bank_tab_labels";
    private const string Template = "Tab {0}";
    private static readonly ConditionalWeakTable<BankTabInventory, object> Edited = new();

    private static T? Part<T>(object owner, string name) where T : class =>
        owner.GetType().GetProperty(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(owner) as T;

    private static Dictionary<string, int> GeneratedNames()
    {
        var templates = new HashSet<string>(StringComparer.Ordinal) { Template };
        foreach (string locale in TranslationServer.GetLoadedLocales())
        {
            var pack = TranslationServer.FindTranslations(locale, exact: true).FirstOrDefault();
            if (pack == null) continue;
            string pattern = pack.GetMessage(Template);
            if (!string.IsNullOrEmpty(pattern) && pattern.Contains("{0}", StringComparison.Ordinal)) templates.Add(pattern);
        }
        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        // BankInventoryComponent.CanAddNewTab limits a bank to 50 tabs.
        foreach (string pattern in templates)
            for (int number = 1; number <= 50; ++number)
                names.TryAdd(pattern.Replace("{0}", number.ToString(CultureInfo.InvariantCulture)), number);
        return names;
    }

    internal static void Watch(BankActiveView view)
    {
        if (view.HasMeta(Hook)) return;
        view.SetMeta(Hook, true);
        void Bind()
        {
            if (Part<BankInventoryComponentView>(view, "InventoryView") is not { } inventory ||
                Part<Container>(inventory, "TabButtonContainer") is not { } row ||
                Part<Dictionary<BankTabInventory, TabButton>>(inventory, "TabButtons") is not { } tabs ||
                Part<Label>(view, "ContextMenuTabName") is not { } title) return;

            var names = GeneratedNames();
            var localized = new LocalizedString(Template);
            var user = LocalSettingsManager.User;
            bool pending = false;
            void Schedule()
            {
                if (pending || !GodotObject.IsInstanceValid(view) || !view.IsInsideTree()) return;
                pending = true;
                Callable.From(Refresh).CallDeferred();
            }
            void LanguageChanged(object? sender, EventArgs args) => Schedule();
            void Refresh()
            {
                pending = false;
                if (!GodotObject.IsInstanceValid(view) || !view.IsInsideTree() || !GodotObject.IsInstanceValid(row)) return;
                // A player can create "Tab 1" and its equivalent in another locale.
                // Keep distinct names visible in that case instead of hiding a collision.
                var used = new HashSet<string>(tabs.Keys.Select(t => t.Label), StringComparer.Ordinal);
                foreach (var (tab, button) in tabs)
                {
                    if (!GodotObject.IsInstanceValid(button) || !button.IsInsideTree() ||
                        Part<Label>(button, "TabLabel") is not { } caption ||
                        Part<LineEdit>(button, "LabelLineEdit") is not { } editor) continue;
                    if (!button.HasMeta(Hook))
                    {
                        button.SetMeta(Hook, true);
                        editor.VisibilityChanged += () =>
                        {
                            if (editor.IsVisibleInTree()) editor.Text = tab.Label;
                            else Schedule();
                        };
                        editor.TextChanged += _ =>
                        {
                            Edited.GetValue(tab, static _ => new object());
                            Schedule();
                        };
                        caption.MinimumSizeChanged += Schedule;
                    }

                    string text = tab.Label;
                    if (!Edited.TryGetValue(tab, out _) && names.TryGetValue(text, out int number))
                    {
                        string candidate = localized.Format(number);
                        if (used.Add(candidate)) text = candidate;
                    }
                    if (!editor.Visible && caption.Text != text) caption.Text = text;
                    if (title.IsVisibleInTree() && ReferenceEquals(Part<BankTabInventory>(view, "ContextMenuTab"), tab)
                        && title.Text != text) title.Text = text;
                }
            }

            // A locale can change without a User.Language write, e.g. when
            // another add-on updates TranslationServer directly. Observe a
            // native translated button instead of polling every tab each tick.
            if (Part<Button>(inventory, "SortTabButton") is { } sort)
            {
                string current = TranslationServer.GetLocale();
                sort.Draw += () =>
                {
                    string locale = TranslationServer.GetLocale();
                    if (string.Equals(current, locale, StringComparison.Ordinal)) return;
                    current = locale;
                    Schedule();
                };
            }
            row.ChildOrderChanged += Schedule;
            title.VisibilityChanged += Schedule;
            view.VisibilityChanged += Schedule;
            view.TreeEntered += () => { user.LanguageChanged += LanguageChanged; Schedule(); };
            view.TreeExiting += () => user.LanguageChanged -= LanguageChanged;
            if (view.IsInsideTree()) user.LanguageChanged += LanguageChanged;
            Schedule();
        }
        if (view.IsNodeReady()) Bind();
        else view.Ready += Bind;
    }
}
