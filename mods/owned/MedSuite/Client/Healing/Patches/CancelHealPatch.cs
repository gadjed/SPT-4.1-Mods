using MedSuite.Client.Healing;
using System.Reflection;
using EFT;
using EFT.HealthSystem;
using SPT.Reflection.Patching;

namespace MedSuite.Client.Healing.Patches;

internal class CancelHealPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(PlayerHealthController).GetMethod(nameof(PlayerHealthController.CancelApplyingItem));
    }

    [PatchPrefix]
    private static void Prefix(Player ___Player)
    {
        if (___Player != null && ___Player.IsYourPlayer)
        {
            HealingSession.RequestCancel();
        }
    }
}
