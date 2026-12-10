using MedSuite.Client.AutoMed;
using System;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace MedSuite.Client.AutoMed.Patches;

/// <summary>
/// Refresh when the stash / character inventory screen opens.
/// </summary>
internal class InventoryScreenShowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        // Show(..., InventoryController controller, ...)
        foreach (var method in AccessTools.GetDeclaredMethods(typeof(InventoryScreen)))
        {
            if (method.Name != "Show")
            {
                continue;
            }

            var parameters = method.GetParameters();
            if (parameters.Length >= 2 && typeof(InventoryController).IsAssignableFrom(parameters[1].ParameterType))
            {
                return method;
            }
        }

        throw new InvalidOperationException(
            "[MedSuite:AutoMed] InventoryScreen.Show(InventoryController) not found."
        );
    }

    // Parameter name MUST match the game method ("controller"), or Harmony throws and aborts remaining patches.
    [PatchPostfix]
    public static void Postfix(InventoryController controller)
    {
        if (controller == null)
        {
            return;
        }

        MedHotkeyBinder.RequestRefresh(controller);
    }
}

/// <summary>
/// Refresh after any successful move involving the local inventory (stash ↔ pockets/rig).
/// </summary>
internal class MoveOperationRaiseEventsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(MoveResult), nameof(MoveResult.RaiseEvents))!;
    }

    // Positional args: the game renamed the first parameter (owner -> itemController in 4.1),
    // and a name mismatch makes Harmony reject the whole patch.
    [PatchPostfix]
    public static void Postfix(MoveResult __instance, IItemOwner __0, CommandStatus __1)
    {
        var owner = __0;
        var status = __1;
        if (status != CommandStatus.Succeed || owner is not InventoryController controller)
        {
            return;
        }

        if (!InventoryOwnerUtil.IsLocalPlayerInventory(controller))
        {
            return;
        }

        var item = __instance.Item;
        if (item == null)
        {
            return;
        }

        if (!MedItemClassifier.IsMedkit(item)
            && !MedItemClassifier.IsBleedStopper(item)
            && !MedItemClassifier.IsBandage(item))
        {
            return;
        }

        MedHotkeyBinder.RequestRefresh(controller);
    }
}
