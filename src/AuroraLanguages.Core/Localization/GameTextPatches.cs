using System;
using System.Linq;
using Aurora.Shared;
using GamesByMalcs.Melvor2.Components.Loadouts;
using GamesByMalcs.Melvor2.Components.ToolbeltEquipping;
using GamesByMalcs.Melvor2.CustomControls;
using GamesByMalcs.Melvor2.Localization;
using GamesByMalcs.Melvor2.Settings;
using Godot;

namespace AuroraLanguages.Core;

/// <summary>Runtime-only corrections. Keep the game's original values, actions and save format.</summary>
public static class GameTextPatches
{
    private const string FarmClear = "Aurora.ClearPlantedCrop";
    private const string FarmWater = "Aurora.WaterPlantedCrop";
    private const string AnimalFeed = "Aurora.AnimalFeed";
    private const string UpgradeItem = "Aurora.UpgradeItem";
    private const string WidthHook = "aurora_toolbelt_width";

    private static SceneTree? installedTree;
    private const string Installed = "aurora_game_text_patches";

    internal static void Release(SceneTree tree)
    {
        if (!ReferenceEquals(installedTree, tree)) return;
        installedTree = null;
        tree.NodeAdded -= OnNodeAdded;
        tree.RemoveMeta(Installed);
    }

    public static void Install(SceneTree tree)
    {
        if (tree.HasMeta(Installed)) return;
        foreach (string code in TranslationServer.GetLoadedLocales())
        {
            Translation? resource = TranslationServer.FindTranslations(code, exact: true).FirstOrDefault();
            if (resource == null) continue;
            bool english = code.StartsWith("en_", StringComparison.OrdinalIgnoreCase) || code == "en";
            RestoreImportedMessages(resource);
            if (english)
                foreach (var (key, text) in NativeSheet.English.Value)
                    if (resource.GetMessage(key).ToString() == key)
                        resource.AddMessage(key, text);
            bool traditional = code.Contains("TW", StringComparison.OrdinalIgnoreCase)
                || code.Contains("Hant", StringComparison.OrdinalIgnoreCase);
            // Unknown locales keep the installed wording rather than the English UI fallback.
            string language = TextCatalog.ResolveLanguage(code);
            bool supported = language.StartsWith(code.Split('_')[0] + "_", StringComparison.OrdinalIgnoreCase);
            void Scene(string key, string template, string source)
            {
                string text = supported ? TextCatalog.TForLanguage(language, template) : resource.GetMessage(source).ToString();
                resource.AddMessage(key, string.IsNullOrEmpty(text) ? source : text);
            }

            Scene(FarmClear, "scene.crop", "Clear");
            Scene(FarmWater, "scene.water", "Water");
            Scene(UpgradeItem, "scene.upgrade", "Upgrade");
            Scene(AnimalFeed, "scene.feed", "Food");
            if (!code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) continue;
            ChineseCorrections.Install(resource, traditional);
        }
        installedTree = tree;
        tree.SetMeta(Installed, true);
        tree.NodeAdded += OnNodeAdded;
        Visit(tree.Root);

        // Editing a loaded translation does not notify already visible controls.
        // The game's numeric labels cache their text until the next value or locale change.
        if (TranslationServer.GetLocale().StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            tree.Root.PropagateNotification((int)Node.NotificationTranslationChanged);
    }

    private static void RestoreImportedMessages(Translation resource)
    {
        foreach (string key in resource.GetMessageList())
        {
            // The imported PO sometimes has a backslash followed by a real newline.
            // Keep the scene's lookup key but render a line break in the tooltip.
            if (!key.Contains("\\\n", StringComparison.Ordinal)) continue;
            string sceneKey = key.Replace("\\\n", "\\n");
            if (!string.IsNullOrEmpty(resource.GetMessage(sceneKey))) continue;
            string value = resource.GetMessage(key);
            if (value.Length > 0) resource.AddMessage(sceneKey, value.Replace("\\\n", "\n"));
        }
    }

    private static void Visit(Node node)
    {
        OnNodeAdded(node);
        foreach (Node child in node.GetChildren()) Visit(child);
    }

    internal static string LoadoutName(ActiveLoadoutSlot slot) =>
        slot.Name == slot.Data.DisplayName.Message ? slot.Data.DisplayName.Text : slot.Name;

    // The game persists the English default in the same field as player input.
    // Translate the display only when the bound slot still has its own default name.
    private static void WatchLoadout(Control owner)
    {
        if (owner.HasMeta("aurora_loadout")) return;
        owner.SetMeta("aurora_loadout", true);
        void Bind()
        {
            bool menu = owner is LoadoutSelectMenu;
            if (OptionalApi.Read<Control>(owner, menu ? "CurrentLoadoutLabel" : "SelectButton")
                is not { } display) return;
            ActiveLoadoutSlot? watched = null;
            void OnNameChanged(object? sender, EventArgs args) => Sync();
            void Stop()
            {
                if (watched != null) watched.NameChanged -= OnNameChanged;
                watched = null;
            }
            void Sync()
            {
                if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree() || !GodotObject.IsInstanceValid(display)) return;
                var slot = menu ? OptionalApi.Read<LoadoutComponent>(owner, "Component")?.CurrentLoadout
                    : OptionalApi.Read<ActiveLoadoutSlot>(owner, "Loadout");
                if (slot == null) { Stop(); return; }
                // A folded button receives no minimum-size update when renamed.
                if (slot != watched)
                {
                    Stop();
                    watched = slot;
                    if (watched != null) watched.NameChanged += OnNameChanged;
                }
                bool translate = slot != null && slot.Name == slot.Data.DisplayName.Message;
                var mode = translate ? Node.AutoTranslateModeEnum.Always : Node.AutoTranslateModeEnum.Disabled;
                if (display.AutoTranslateMode != mode) display.AutoTranslateMode = mode;
            }
            owner.TreeExiting += Stop;
            owner.TreeEntered += Sync;
            display.MinimumSizeChanged += Sync;
            display.VisibilityChanged += Sync;
            Sync();
            // A pooled button is bound immediately after entering the tree.
            Callable.From(Sync).CallDeferred();
        }
        if (owner.IsNodeReady()) Bind();
        else owner.Ready += Bind;
    }

    private static void WatchClock(DateTimeOffsetLabel clock)
    {
        if (clock.HasMeta("aurora_clock")) return;
        clock.SetMeta("aurora_clock", true);
        const string suffix = @"h\:mm tt";
        const string prefix = @"tt h\:mm";
        void Apply()
        {
            if (!GodotObject.IsInstanceValid(clock) || !clock.IsInsideTree()) return;
            // The original binds the clock after adding it to the tree. Leave the
            // player's 24-hour setting, other date controls and custom formats alone.
            if (clock.DateTimeFormat != suffix && clock.DateTimeFormat != prefix) return;
            var language = Locale.Current.TwoLetterISOLanguageName;
            clock.DateTimeFormat = language is "zh" or "ja" or "ko" or "tr" ? prefix : suffix;
        }

        var user = LocalSettingsManager.User;
        var settings = LocalSettingsManager.Settings.TimeOfDay;
        void Schedule(object? sender, EventArgs args) => Callable.From(Apply).CallDeferred();
        void Attach()
        {
            user.LanguageChanged += Schedule;
            settings.Use24HourClockChanged += Schedule;
            Callable.From(Apply).CallDeferred();
        }
        clock.TreeExiting += () =>
        {
            user.LanguageChanged -= Schedule;
            settings.Use24HourClockChanged -= Schedule;
        };
        clock.TreeEntered += Attach;
        // A view may be rebound after it has already entered the scene.
        // TranslationServer.SetLocale can also refresh the header without
        // a settings event or any change in the measured label width.
        clock.Draw += Apply;
        clock.MinimumSizeChanged += Apply;
        if (clock.IsInsideTree()) Attach();
    }

    private static void OnNodeAdded(Node node)
    {
        if (node is GamesByMalcs.Melvor2.Entities.Ranching.MovingAnimalSprite animal) PlainPrompts.Watch(animal);
        if (node is DateTimeOffsetLabel clock && clock.Name == "CurrentTime" &&
            clock.Owner is GamesByMalcs.Melvor2.Entities.TimeAndWeather.TimeOfDayHeaderOption)
            WatchClock(clock);
        if (node is GamesByMalcs.Melvor2.GameMenus.Header.GameHeader header) HeaderLayout.Watch(header);
        if (node is GamesByMalcs.Melvor2.Entities.Shop.ShopCategoryButton category)
            InventoryLayout.WrapCategory(category);
        if (node is GamesByMalcs.Melvor2.Entities.Shop.ShopOptionsContainer shop)
            InventoryLayout.WrapOptions(shop);
        if (node is GamesByMalcs.Melvor2.Entities.Bank.BankInventoryComponentView inventory)
            InventoryLayout.WrapInventory(inventory);
        if (node is LoadoutSelectMenu or LoadoutButton) WatchLoadout((Control)node);
        if (node is GamesByMalcs.Melvor2.Entities.Bank.BankActiveView bank) BankTabLabels.Watch(bank);
        if (node is Label feed && feed.Name == "FoodTitle" && feed.Text == "Food" &&
            feed.Owner is GamesByMalcs.Melvor2.Entities.Ranching.RanchingEnclosureView)
            feed.Text = AnimalFeed;
        if (node is HoldForActionButton button)
        {
            if (button.Name == "SellAnimalButton" && button.PressActionText == "Yeet Animal") PlainPrompts.Watch(button);
            if (button.Name == "ClearPlotButton" && button.PressActionText == "Clear") button.PressActionText = FarmClear;
            if (button.Name == "WaterButton" && button.PressActionText == "Water") button.PressActionText = FarmWater;
            if (button.Name == "UpgradeButton" && button.PressActionText == "Upgrade") button.PressActionText = UpgradeItem;
        }
        if (node is not PostfixNumberLabel label || label.Name != "QuantityLabel" ||
            label.GetParent() is not Control anchor || anchor.GetParent() is not ToolbeltSlotView slot ||
            label.HasMeta(WidthHook))
        {
            return;
        }
        label.SetMeta(WidthHook, true);
        // The quantity straddles the metal frame and the item icon. Give just
        // this label a backing, leaving the shared font and other counters alone.
        label.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(0.04f, 0.045f, 0.055f, 0.87f),
            ContentMarginLeft = 2,
            ContentMarginRight = 2,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3
        });
        float baseWidth = slot.CustomMinimumSize.X;
        float innerWidth = anchor.CustomMinimumSize.X;
        void FitQuantity()
        {
            if (!GodotObject.IsInstanceValid(label) || !GodotObject.IsInstanceValid(slot) ||
                !GodotObject.IsInstanceValid(anchor)) return;
            float width = MathF.Ceiling(label.GetMinimumSize().X);
            anchor.CustomMinimumSize = new Vector2(MathF.Max(innerWidth, width), anchor.CustomMinimumSize.Y);
            slot.CustomMinimumSize = new Vector2(MathF.Max(baseWidth, width), slot.CustomMinimumSize.Y);
        }
        label.MinimumSizeChanged += FitQuantity;
        if (label.IsNodeReady()) FitQuantity();
        else label.Ready += FitQuantity;
    }
}
