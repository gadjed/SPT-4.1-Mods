using System.Collections.Generic;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace PackItems.Patches;

/// <summary>
/// Adds «Скласти предмети» to the item context menu for stash containers.
/// </summary>
public sealed class PackItemsContextMenuPatch : ModulePatch
{
    private const string ActionKey = "PackItems";

    // SPT 4.1 / EFT 0.16.9: the dynamic interaction map is the private field _dynamicInteractions.
    private static readonly AccessTools.FieldRef<ContextInteractions<EItemInfoButton>, Dictionary<string, DynamicContextInteraction>> DynamicInteractionsRef =
        AccessTools.FieldRefAccess<ContextInteractions<EItemInfoButton>, Dictionary<string, DynamicContextInteraction>>("_dynamicInteractions");

    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ItemUiContext), nameof(ItemUiContext.GetItemContextInteractions));
    }

    [PatchPostfix]
    private static void Postfix(
        ItemContext itemContext,
        ContextInteractions<EItemInfoButton> __result)
    {
        if (!PackItemsPlugin.Enabled.Value || __result == null || itemContext?.Item == null)
        {
            return;
        }

        if (!PackService.IsAllowedView(itemContext.ViewType))
        {
            return;
        }

        if (!PackService.CanPack(itemContext.Item))
        {
            return;
        }

        var container = (CompoundItem)itemContext.Item;
        string label = PackItemsPlugin.MenuLabel.Value;
        Sprite? icon = PackService.MenuIcon();

        DynamicInteractionsRef(__result)[ActionKey] = new DynamicContextInteraction(
            ActionKey,
            label,
            () => PackService.PackIntoContainer(container),
            icon);
    }
}
