using MedSuite.Client.Defib;
using MedSuite.Client;
using System.Reflection;
using EFT;
using SPT.Reflection.Patching;

namespace MedSuite.Client.Defib.Patches;

/// <summary>
/// Tick bleedout timers for downed allies.
/// </summary>
internal sealed class PlayerUpdateTickPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(Player).GetMethod(nameof(Player.UpdateTick));
    }

    [PatchPostfix]
    private static void Postfix(Player __instance)
    {
        if (!__instance.IsYourPlayer)
        {
            return;
        }

        FikaReviveGuard.Tick(__instance);

        if (MedSuitePlugin.Defib.Enabled.Value)
        {
            AllyDownedTracker.Tick(UnityEngine.Time.deltaTime);
        }
    }
}
