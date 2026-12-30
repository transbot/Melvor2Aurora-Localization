using System;
using System.Linq;
using Godot;

namespace AuroraLanguages.Core;

/// <summary>Keep the native shop and bank controls, letting their groups flow onto a second line.</summary>
internal static class InventoryLayout
{
    private const string Hook = "aurora_wrapped_controls";

    internal static void WrapCategory(Control button)
    {
        var caption = button.GetNodeOrNull<Label>("UnlockedContainer/HBoxContainer/VBoxContainer/HBoxContainer/CategoryName");
        if (caption == null) return;
        var flags = caption.SizeFlagsHorizontal;
        var wrap = caption.AutowrapMode;
        GameTextPatches.OnRelease(caption, () =>
        {
            if (caption.SizeFlagsHorizontal == Control.SizeFlags.ExpandFill) caption.SizeFlagsHorizontal = flags;
            if (caption.AutowrapMode == TextServer.AutowrapMode.WordSmart) caption.AutowrapMode = wrap;
        });
        caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        caption.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    // Run after the native view has resolved its exported paths and initial
    // bindings. Only move intact groups. Signals and input controls stay bound.
    private static void WhenReady(Control view, Action apply)
    {
        if (view.HasMeta(Hook)) return;
        view.SetMeta(Hook, true);
        bool active = true;
        void Wrap()
        {
            if (active && GodotObject.IsInstanceValid(view) && view.IsInsideTree()) apply();
        }
        void Schedule() => Callable.From(Wrap).CallDeferred();
        GameTextPatches.OnRelease(view, () =>
        {
            active = false;
            view.Ready -= Schedule;
            view.RemoveMeta(Hook);
        });
        if (view.IsNodeReady()) Schedule();
        else view.Ready += Schedule;
    }

    private static HFlowContainer Flow(HBoxContainer row, int gap)
    {
        var items = row.GetChildren().OfType<Control>().ToArray();
        var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", gap);
        flow.AddThemeConstantOverride("v_separation", 4);
        row.AddChild(flow);
        var positions = items.Select(item => item.GetIndex()).ToArray();
        foreach (var item in items) item.Reparent(flow, false);
        GameTextPatches.OnRelease(row, () =>
        {
            if (!GodotObject.IsInstanceValid(flow) || flow.GetParent() != row ||
                row.IsQueuedForDeletion() || flow.IsQueuedForDeletion()) return;
            for (int i = 0; i < items.Length; ++i)
            {
                var item = items[i];
                if (!GodotObject.IsInstanceValid(item) || item.GetParent() != flow) continue;
                item.Reparent(row, false);
                row.MoveChild(item, Math.Min(positions[i], row.GetChildCount() - 1));
            }
            if (flow.GetChildCount() != 0) return;
            row.RemoveChild(flow);
            flow.QueueFree();
        });
        return flow;
    }

    internal static void WrapOptions(Control shop) => WhenReady(shop, () =>
    {
        var row = shop.GetNodeOrNull<HBoxContainer>("MarginContainer/HBoxContainer2");
        if (row == null || row.GetNodeOrNull<CheckBox>("ShowLocked") == null ||
            row.GetNodeOrNull<HBoxContainer>("ShopQuantityOptionsView") == null) return;
        Flow(row, row.GetThemeConstant("separation"));
    });

    internal static void WrapInventory(Control inventory) => WhenReady(inventory, () =>
    {
        // In this game version the toolbar floats above the first row of
        // tabs. Increase its reserved height as groups wrap, and release it
        // again on resize, switching language or disabling auto-sort.
        var outer = inventory.GetNodeOrNull<MarginContainer>("MarginContainer/Control/MarginContainer");
        var body = inventory.GetNodeOrNull<MarginContainer>("MarginContainer/PanelContainer/MarginContainer");
        var row = outer?.GetNodeOrNull<HBoxContainer>("PanelContainer2/MarginContainer2/HBoxContainer");
        var search = row?.GetNodeOrNull<Control>("HBoxContainer2/ItemSearchBar");
        var sorting = row?.GetNodeOrNull<HBoxContainer>("VBoxContainer4/HBoxContainer2");
        if (outer == null || body == null || row == null || search == null || sorting == null ||
            outer.AnchorRight != 1 || outer.Scale != Vector2.One || row.GetChildCount() != 5) return;
        var inset = body.GetThemeConstant("margin_top");
        var height = outer.OffsetBottom - outer.OffsetTop;
        var grow = outer.GrowVertical;
        var oldSize = search.CustomMinimumSize;
        var flags = search.SizeFlagsHorizontal;
        void Track(Control control, string key)
        {
            bool had = control.HasThemeConstantOverride(key);
            int old = control.GetThemeConstant(key);
            GameTextPatches.OnRelease(control, () =>
            {
                if (had) control.AddThemeConstantOverride(key, old);
                else control.RemoveThemeConstantOverride(key);
            });
        }
        Track(outer, "margin_left");
        Track(outer, "margin_right");
        Track(body, "margin_top");
        GameTextPatches.OnRelease(search, () =>
        {
            search.CustomMinimumSize = oldSize;
            search.SizeFlagsHorizontal = flags;
        });
        outer.GrowVertical = Control.GrowDirection.End;
        outer.AddThemeConstantOverride("margin_left", 4);
        outer.AddThemeConstantOverride("margin_right", 4);
        search.CustomMinimumSize = new Vector2(Math.Min(168, search.CustomMinimumSize.X), search.CustomMinimumSize.Y);
        search.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Flow(sorting, sorting.GetThemeConstant("separation"));
        Flow(row, 12);

        void ReserveSpace()
        {
            if (!GodotObject.IsInstanceValid(body) || !GodotObject.IsInstanceValid(outer)) return;
            int top = inset + Math.Max(0, (int)Math.Ceiling(outer.Size.Y - height));
            if (body.GetThemeConstant("margin_top") != top)
                body.AddThemeConstantOverride("margin_top", top);
        }
        GameTextPatches.OnRelease(outer, () =>
        {
            outer.Resized -= ReserveSpace;
            outer.GrowVertical = grow;
        });
        outer.Resized += ReserveSpace;
        ReserveSpace();
    });
}
