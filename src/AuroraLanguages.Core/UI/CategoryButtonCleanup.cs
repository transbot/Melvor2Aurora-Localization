using System.Collections.Generic;
using Aurora.Shared;
using GamesByMalcs.Melvor2.Components.CategorizedCraftingAction;
using GamesByMalcs.Melvor2.Entities.Farming;
using GamesByMalcs.Melvor2.Entities.Hunting;
using Godot;

namespace AuroraLanguages.Core.UI;

/// <summary>Release detached buttons left behind by a destroyed category selector.</summary>
internal static class CategoryButtonCleanup
{
    private const string Installed = "aurora_category_cleanup";

    private static SceneTree? installedTree;
    private static int generation;

    internal static void Install(SceneTree tree)
    {
        if (tree.HasMeta(Installed)) return;
        tree.SetMeta(Installed, true);
        installedTree = tree;
        tree.NodeRemoved += OnNodeRemoved;
    }

    internal static void Release(SceneTree tree)
    {
        if (!ReferenceEquals(installedTree, tree)) return;
        installedTree = null;
        generation++;
        tree.NodeRemoved -= OnNodeRemoved;
        tree.RemoveMeta(Installed);
    }

    private static void OnNodeRemoved(Node node)
    {
        if (installedTree is not { } tree) return;
        switch (node)
        {
            case RecipeCategorySelect: Observe<RecipeCategoryButton>(tree, node); break;
            case FarmingCategorySelect: Observe<FarmingCategoryButton>(tree, node); break;
            case HuntingLocationSelect: Observe<HuntingLocationButton>(tree, node); break;
        }
    }

    private static void Observe<T>(SceneTree tree, Node selector) where T : Node
    {
        if (OptionalApi.Read<Stack<T>>(selector, "ButtonPool") is not { } pool) return;
        int current = generation;
        ulong owner = selector.GetInstanceId();
        tree.Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() =>
        {
            if (generation != current || GodotObject.IsInstanceIdValid(owner)) return;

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
