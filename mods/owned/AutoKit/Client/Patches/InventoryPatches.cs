using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using EFT.UI.Insurance;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace AutoKit.Client.Patches;

internal class EquipmentTabShowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(EquipmentTab),
            nameof(EquipmentTab.Show),
            [
                typeof(ItemContext),
                typeof(InventoryEquipment),
                typeof(InventoryController),
                typeof(SkillManager),
                typeof(InsuranceCompany),
                typeof(bool),
            ]
        )!;
    }

    // Positional arguments: parameter names change between game builds.
    [PatchPostfix]
    public static void Postfix(EquipmentTab __instance, InventoryController __2, bool __5)
    {
        if (__5 || __2 == null)
        {
            AutoKitButton.Hide();
            return;
        }

        AutoKitButton.Show(__instance, __2);
    }
}

/// <summary>The tactical vest slot view is built here; it anchors the button without Insurance Control.</summary>
internal class ContainersPanelShowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(ContainersPanel),
            nameof(ContainersPanel.Show),
            [
                typeof(ItemContext),
                typeof(InventoryEquipment),
                typeof(InventoryController),
                typeof(SkillManager),
                typeof(InsuranceCompany),
                typeof(bool),
            ]
        )!;
    }

    [PatchPostfix]
    public static void Postfix(ContainersPanel __instance, bool __5)
    {
        if (__5)
        {
            return;
        }

        var views = Traverse.Create(__instance).Field("_slotViews").GetValue<Dictionary<EquipmentSlot, SlotView>>();
        if (views != null && views.TryGetValue(EquipmentSlot.TacticalVest, out var vest))
        {
            AutoKitButton.VestSlot = vest;
        }
    }
}

internal class EquipmentTabHidePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(EquipmentTab), nameof(EquipmentTab.Hide))!;
    }

    [PatchPostfix]
    public static void Postfix()
    {
        AutoKitButton.Hide();
    }
}
