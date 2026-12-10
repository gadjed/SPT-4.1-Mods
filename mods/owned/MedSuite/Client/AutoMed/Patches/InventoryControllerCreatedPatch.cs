using MedSuite.Client.AutoMed;
using MedSuite.Client;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace MedSuite.Client.AutoMed.Patches;

/// <summary>
/// Bind once when the in-raid player inventory controller is created.
/// </summary>
internal class InventoryControllerCreatedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(Player.PlayerInventoryController).GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            [typeof(Player), typeof(Profile), typeof(bool)],
            null
        )!;
    }

    [PatchPostfix]
    public static void Postfix(Player.PlayerInventoryController __instance)
    {
        if (!InventoryOwnerUtil.IsLocalPlayerInventory(__instance))
        {
            return;
        }

        MedHotkeyBinder.RequestRefresh(__instance);
    }
}

/// <summary>
/// Bind once when the main-menu / stash inventory controller is created (OfflineInventoryController).
/// </summary>
internal class StashInventoryControllerCreatedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        var type = typeof(OfflineInventoryController);
        if (type == null)
        {
            MedSuitePlugin.Log.LogError(
                "[MedSuite:AutoMed] Could not find stash InventoryController type (OfflineInventoryController)."
            );
            // Return a harmless method so Enable() does not throw; patch will no-op.
            return typeof(object).GetMethod(nameof(ToString))!;
        }

        var ctor = type.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            [typeof(IClientSession), typeof(Profile), typeof(string)],
            null
        );

        if (ctor == null)
        {
            MedSuitePlugin.Log.LogError(
                $"[MedSuite:AutoMed] Could not find ctor on {type.FullName}."
            );
            return typeof(object).GetMethod(nameof(ToString))!;
        }

        return ctor;
    }

    [PatchPostfix]
    public static void Postfix(InventoryController __instance)
    {
        if (!InventoryOwnerUtil.IsLocalPlayerInventory(__instance))
        {
            return;
        }

        MedHotkeyBinder.RequestRefresh(__instance);
    }
}

/// <summary>
/// Refresh after the main menu inventory finishes initializing (covers already-equipped meds).
/// </summary>
internal class MainMenuInventoryReadyPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(MainMenuShowOperation), "Init")!;
    }

    [PatchPostfix]
    public static async void Postfix(MainMenuShowOperation __instance, Task __result)
    {
        if (__result != null)
        {
            await __result;
        }

        var controller = __instance?.InventoryController;
        if (controller == null)
        {
            return;
        }

        MedHotkeyBinder.RequestRefresh(controller);
    }
}
