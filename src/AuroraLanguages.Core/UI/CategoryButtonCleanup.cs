using System.Collections.Generic;
using System.Reflection;
using GamesByMalcs.Melvor2.Components.CategorizedCraftingAction;
using GamesByMalcs.Melvor2.Entities.Farming;
using GamesByMalcs.Melvor2.Entities.Hunting;
using Godot;

namespace AuroraLanguages.Core.UI;

/// <summary>Release detached buttons left behind by a destroyed category selector.</summary>
internal static class CategoryButtonCleanup
{
    private const string Installed = "aurora_category_cleanup";

    internal static void Install(SceneTree tree)
    {
        if (tree.HasMeta(Installed)) return;
        tree.SetMeta(Installed, true);
        tree.NodeRemoved += node =>
        {
            switch (node)
            {
                case RecipeCategorySelect:
                    Observe<RecipeCategoryButton>(tree, node);
                    break;
                case FarmingCategorySelect:
                    Observe<FarmingCategoryButton>(tree, node);
                    break;
                case HuntingLocationSelect:
                    Observe<HuntingLocationButton>(tree, node);
                    break;
            }
        };
    }

    private static void Observe<T>(SceneTree tree, Node selector) where T : Node
    {
        // These selectors detach category buttons in Clear() and reuse them on the
        // next bind. Removing a view temporarily must not invalidate that cache.
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        if (selector.GetType().GetProperty("ButtonPool", flags)?.GetValue(selector) is not Stack<T> pool)
            return;

        ulong owner = selector.GetInstanceId();
        tree.Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() =>
        {
            if (GodotObject.IsInstanceIdValid(owner)) return;

            // Only the dead owner's private pool is eligible. Never free a
            // reparented button, or one already cleaned by the game itself.
            while (pool.TryPop(out T? button))
            {
                if (GodotObject.IsInstanceValid(button) && !button.IsQueuedForDeletion() &&
                    !button.IsInsideTree() && button.GetParent() == null)
                    button.QueueFree();
            }
        }), (uint)GodotObject.ConnectFlags.OneShot);
    }
}
