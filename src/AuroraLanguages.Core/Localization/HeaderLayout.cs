using System;
using Godot;

namespace AuroraLanguages.Core;

/// <summary>Keep the character menu reachable when a translation widens the native header.</summary>
internal static class HeaderLayout
{
    internal static void Watch(Control header)
    {
        if (header.HasMeta("aurora_header_fit")) return;
        header.SetMeta("aurora_header_fit", true);
        void Ready() => Bind(header);
        if (header.IsNodeReady()) Ready();
        else header.Ready += Ready;
        GameTextPatches.OnRelease(header, () =>
        {
            header.Ready -= Ready;
            header.RemoveMeta("aurora_header_fit");
        });
    }

    private static void Bind(Control header)
    {
        var panel = header.GetNodeOrNull<PanelContainer>("PanelContainer");
        var grid = panel?.GetNodeOrNull<GridContainer>("GridContainer");
        var middle = grid?.GetNodeOrNull<PanelContainer>("MiddleContainer");
        if (panel == null || grid == null || middle == null || panel.Scale != Vector2.One ||
            panel.AnchorRight != 1 || panel.AnchorBottom != 1) return;

        var teaser = grid.GetNodeOrNull<HBoxContainer>("RightContainer/RightContainer/HBoxContainer2/HBoxContainer3");
        // Only the inactive announcement in the alpha build may be folded away.
        if (teaser?.GetNodeOrNull<Label>("VBoxContainer/Label2")?.Text != "Coming soon" ||
            !teaser.Visible || teaser.FindChildren("*", "BaseButton").Count != 0) teaser = null;
        Vector2 original = middle.CustomMinimumSize;
        float originalBottom = panel.OffsetBottom;
        int gap = grid.GetThemeConstant("h_separation");
        bool active = true;
        var grow = panel.GrowHorizontal;
        bool hadGap = grid.HasThemeConstantOverride("h_separation");
        bool pending = false;
        void Fit()
        {
            pending = false;
            if (!active || !GodotObject.IsInstanceValid(header) || !header.IsInsideTree() ||
                !GodotObject.IsInstanceValid(panel) || !GodotObject.IsInstanceValid(grid) ||
                !GodotObject.IsInstanceValid(middle) || header.Size.X < 1) return;
            float width = header.Size.X;
            // Keep all actual buttons, their focus order and click targets. Prefer
            // removing decorative space to reducing the size of text or icons.
            bool compact = width < 1560;
            if (GodotObject.IsInstanceValid(teaser)) teaser!.Visible = !compact;
            middle.CustomMinimumSize = compact ? new Vector2(0, original.Y) : original;
            int targetGap = compact ? Math.Min(gap, 4) : gap;
            if (grid.GetThemeConstant("h_separation") != targetGap)
                grid.AddThemeConstantOverride("h_separation", targetGap);
            float needed = Math.Max(1, panel.GetCombinedMinimumSize().X);
            float scale = Math.Min(1, width / needed);
            panel.GrowHorizontal = scale < 1 ? Control.GrowDirection.End : Control.GrowDirection.Both;
            panel.OffsetBottom = originalBottom + header.Size.Y * (1 / scale - 1);
            panel.Scale = new Vector2(scale, scale);
        }
        void Schedule()
        {
            if (pending) return;
            pending = true;
            Callable.From(Fit).CallDeferred();
        }
        header.Resized += Schedule;
        panel.MinimumSizeChanged += Schedule;
        header.VisibilityChanged += Schedule;
        GameTextPatches.OnRelease(header, () =>
        {
            active = false;
            header.Resized -= Schedule;
            header.VisibilityChanged -= Schedule;
            if (GodotObject.IsInstanceValid(panel))
            {
                panel.MinimumSizeChanged -= Schedule;
                panel.Scale = Vector2.One;
                panel.OffsetBottom = originalBottom;
                panel.GrowHorizontal = grow;
            }
            if (GodotObject.IsInstanceValid(teaser)) teaser!.Visible = true;
            if (GodotObject.IsInstanceValid(middle)) middle.CustomMinimumSize = original;
            if (GodotObject.IsInstanceValid(grid))
            {
                if (hadGap) grid.AddThemeConstantOverride("h_separation", gap);
                else grid.RemoveThemeConstantOverride("h_separation");
            }
        });
        Schedule();
    }
}
