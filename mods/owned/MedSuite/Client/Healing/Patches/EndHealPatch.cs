using MedSuite.Client.Healing;
using MedSuite.Client;
using MedSuite.Client.Defib;
using System.Reflection;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace MedSuite.Client.Healing.Patches;

internal class EndHealPatch : ModulePatch
{
    private static FieldInfo? _playerField;

    protected override MethodBase GetTargetMethod()
    {
        _playerField = AccessTools.Field(typeof(Player.MedsController), "_player");
        return typeof(Player.MedsController.MedsInHandsOperation).GetMethod("OnEffectRemoved");
    }

    [PatchPrefix]
    private static bool Prefix(Player.MedsController.MedsInHandsOperation __instance, IHealthEffect effect)
    {
        if (HealingSession.CancelRequested)
        {
            __instance.ClearQueue();
            __instance.Finish();
            HealingSession.End();
            return true;
        }

        // Fika downed: never keep a heal running — Fika owns the hands until the revive.
        if (FikaReviveGuard.IsDowned((Player?)_playerField?.GetValue(__instance._controller)))
        {
            HealingSession.End();
            return true;
        }

        if (!MedSuitePlugin.Healing.ContinuousHealing.Value)
        {
            HealingSession.End();
            return true;
        }

        // Only continue after a real med effect finishes (keeps bleed/fracture vanilla flow on DoMedEffect).
        if (effect is not IMedEffect)
        {
            return false;
        }

        var player = (Player?)_playerField?.GetValue(__instance._controller);
        if (player == null || !player.IsYourPlayer)
        {
            return true;
        }

        var item = __instance._controller.Item;
        var allowMedical = MedSuitePlugin.Healing.HealLimbs.Value && item is Medical;
        if (item is not MedKit && !allowMedical)
        {
            HealingSession.End();
            return true;
        }

        if (item is not Meds medsItem)
        {
            HealingSession.End();
            return true;
        }

        HealingSession.ApplyScratchHeals(player, medsItem);

        if (!HealingSession.HasUsableResource(medsItem))
        {
            HealingSession.End();
            return true;
        }

        if (!player.ActiveHealthController.CanApplyItem(__instance._controller.Item, EBodyPart.Common))
        {
            HealingSession.End();
            return true;
        }

        player.HealthController.EffectRemovedEvent -= __instance.OnEffectRemoved;
        var originalDelay = ActiveHealthController.Effect.EffectsSettings.MedEffect.MedKitStartDelay;
        ActiveHealthController.Effect.EffectsSettings.MedEffect.MedKitStartDelay =
            MedSuitePlugin.Healing.HealDelay.Value;

        var newEffect = player.ActiveHealthController.DoMedEffect(
            __instance._controller.Item,
            EBodyPart.Common,
            1f
        );

        if (newEffect == null)
        {
            __instance.State = Player.EOperationState.Finished;
            __instance._controller.FailedToApply = true;
            var callback = __instance._onUsedCallback;
            __instance._onUsedCallback = null;
            callback(__instance._controller);
            ActiveHealthController.Effect.EffectsSettings.MedEffect.MedKitStartDelay = originalDelay;
            HealingSession.End();
            return false;
        }

        player.HealthController.EffectRemovedEvent += __instance.OnEffectRemoved;
        ActiveHealthController.Effect.EffectsSettings.MedEffect.MedKitStartDelay = originalDelay;

        if (MedSuitePlugin.Healing.ResetAnimation.Value && item is not Medical)
        {
            HealingSession.AnimationVariant++;
            var variantCount = 0;
            if (__instance._controller.Item.TryGetItemComponent(out AnimationVariantsComponent animationVariants))
            {
                variantCount = animationVariants.VariantsNumber;
            }

            var newAnim = (int)Mathf.Repeat(HealingSession.AnimationVariant, Mathf.Max(variantCount, 1));
            var animator = __instance._controller.FirearmsAnimator;
            if (animator != null)
            {
                var mult = player.Skills.SurgerySpeed.Value / 100f;
                animator.SetUseTimeMultiplier(1f + mult);
                if (animator.HasNextLimb())
                {
                    animator.SetNextLimb(true);
                    animator.SetActiveParam(false, false);
                }

                animator.SetAnimationVariant(newAnim);
            }
        }

        return false;
    }
}
