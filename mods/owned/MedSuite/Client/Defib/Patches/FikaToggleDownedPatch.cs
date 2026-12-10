using MedSuite.Client.Defib;
using System.Reflection;
using EFT;
using SPT.Reflection.Patching;

namespace MedSuite.Client.Defib.Patches;

/// <summary>
/// Hooks Fika's <c>FikaPlayer.ToggleDowned(bool)</c> (only enabled when Fika is installed)
/// so MedSuite stops healing on down and verifies the player state after a revive.
/// </summary>
internal sealed class FikaToggleDownedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return FikaReviveGuard.ToggleDownedMethod!;
    }

    [PatchPostfix]
    private static void Postfix(Player __instance, bool downed)
    {
        if (__instance == null || !__instance.IsYourPlayer)
        {
            return;
        }

        FikaReviveGuard.OnLocalDownedChanged(__instance, downed);
    }
}
