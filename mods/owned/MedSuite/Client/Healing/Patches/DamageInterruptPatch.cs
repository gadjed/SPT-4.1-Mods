using MedSuite.Client.Healing;
using MedSuite.Client;
using MedSuite.Client.Defib;
using System.Reflection;
using EFT;
using EFT.Ballistics;
using SPT.Reflection.Patching;

namespace MedSuite.Client.Healing.Patches;

/// <summary>
/// Abort healing and return the last weapon when the local player takes HP damage.
/// Runs as a postfix so a lethal hit is seen *after* Fika has downed the player: in that case
/// only the healing session is closed — re-equipping a weapon there raced Fika's switch to
/// empty hands and left the player with unusable hands after the revive.
/// </summary>
internal class DamageInterruptPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(Player).GetMethod(
            nameof(Player.ApplyDamageInfo),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
        );
    }

    [PatchPostfix]
    private static void Postfix(Player __instance, DamageInfo damageInfo)
    {
        if (!HealingSession.IsHealing || __instance == null || !__instance.IsYourPlayer)
        {
            return;
        }

        if (FikaReviveGuard.IsDowned(__instance) || !__instance.HealthController.IsAlive)
        {
            HealingSession.End();
            return;
        }

        if (!MedSuitePlugin.Healing.CancelOnDamage.Value)
        {
            return;
        }

        if (damageInfo.Damage <= 0f)
        {
            return;
        }

        HealingSession.InterruptAndRestoreWeapon(__instance);
    }
}
