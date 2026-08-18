using MedSuite.Client;
using System;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace MedSuite.Client.Defib;

internal static class AllyReviveService
{
    private static bool _busy;

    public static bool TryStartReviveFromDefib(Player local, Item defib)
    {
        if (_busy || local == null || !MedSuitePlugin.Defib.Enabled.Value)
        {
            return false;
        }

        if (!AllyUtil.IsDefibrillator(defib))
        {
            return false;
        }

        if (!local.HealthController.IsAlive)
        {
            return false;
        }

        var ally = AllyUtil.FindNearestDownedAlly(local, MedSuitePlugin.Defib.ReviveRange.Value);
        if (ally == null)
        {
            // Fika: teammate is a ragdoll ObservedPlayer, not in this mod's downed tracker.
            if (TryFindFikaRevive(local, out var fikaPlayer, out var interactable))
            {
                if (local.CurrentState is not IdleStateClass)
                {
                    NotificationManagerClass.DisplayWarningNotification("Stand still to revive.");
                    return true;
                }

                if (interactable != null && InvokeFikaStartRevive(local, interactable))
                {
                    if (MedSuitePlugin.Defib.ConsumeDefibrillator.Value)
                    {
                        ConsumeDefibrillator(local, defib);
                    }

                    MedSuitePlugin.DefibDebug($"Started Fika revive on {fikaPlayer?.ProfileId}");
                    return true;
                }
            }

            NotificationManagerClass.DisplayMessageNotification(
                "No downed ally in range.",
                ENotificationDurationType.Default,
                ENotificationIconType.Alert,
                Color.yellow
            );
            return true; // consume the hotkey press; don't TryProceed barter item
        }

        if (local.CurrentState is not IdleStateClass)
        {
            NotificationManagerClass.DisplayWarningNotification("Stand still to revive.");
            return true;
        }

        // GamePlayerOwner is usually on the same GameObject as the local Player.
        var owner = local.GetComponent<GamePlayerOwner>()
            ?? local.GetComponentInParent<GamePlayerOwner>()
            ?? local.gameObject.GetComponentInChildren<GamePlayerOwner>();

        var reviveTime = MedSuitePlugin.Defib.ReviveTime.Value;
        var allyId = ally.ProfileId;
        var allyName = ally.Profile?.Nickname ?? "Ally";

        _busy = true;
        owner?.ShowObjectivesPanel($"Reviving {allyName}", reviveTime);

        try
        {
            local.CurrentManagedState.Plant(true, false, reviveTime, success =>
            {
                try
                {
                    owner?.CloseObjectivesPanel();

                    if (!success || !local.HealthController.IsAlive)
                    {
                        MedSuitePlugin.DefibDebug("Revive channel cancelled.");
                        return;
                    }

                    var target = Comfort.Common.Singleton<GameWorld>.Instance?.GetAlivePlayerByProfileID(allyId);
                    if (target == null || !AllyDownedTracker.IsDowned(allyId))
                    {
                        NotificationManagerClass.DisplayWarningNotification("Ally is no longer revivable.");
                        return;
                    }

                    ApplyRevive(target);

                    if (MedSuitePlugin.Defib.ConsumeDefibrillator.Value)
                    {
                        ConsumeDefibrillator(local, defib);
                    }

                    NotificationManagerClass.DisplayMessageNotification(
                        $"{allyName} revived.",
                        ENotificationDurationType.Default,
                        ENotificationIconType.Default,
                        Color.green
                    );
                }
                catch (Exception ex)
                {
                    MedSuitePlugin.Log.LogError($"[MedSuite:Defib] Revive callback failed: {ex}");
                }
                finally
                {
                    _busy = false;
                }
            });
        }
        catch (Exception ex)
        {
            _busy = false;
            owner?.CloseObjectivesPanel();
            MedSuitePlugin.Log.LogError($"[MedSuite:Defib] Failed to start revive plant: {ex}");
            return true;
        }

        MedSuitePlugin.DefibDebug($"Started revive channel on {allyId}");
        return true;
    }

    private static void ApplyRevive(Player ally)
    {
        var hc = ally.ActiveHealthController;
        if (hc == null)
        {
            return;
        }

        hc.IsAlive = true;

        if (MedSuitePlugin.Defib.FullHealOnRevive.Value)
        {
            hc.RestoreFullHealth();
        }
        else
        {
            foreach (EBodyPart part in Enum.GetValues(typeof(EBodyPart)))
            {
                if (part == EBodyPart.Common)
                {
                    continue;
                }

                if (hc.IsBodyPartDestroyed(part))
                {
                    hc.FullRestoreBodyPart(part);
                }

                try
                {
                    hc.RemoveNegativeEffects(part);
                }
                catch
                {
                    // Some builds gate RemoveNegativeEffects.
                }
            }
        }

        try
        {
            ally.MovementContext.IsInPronePose = false;
            ally.MovementContext.SetPoseLevel(1f, false);
        }
        catch
        {
            // ignore
        }

        AllyDownedTracker.OnRevived(ally);
    }

    private static void ConsumeDefibrillator(Player local, Item defib)
    {
        try
        {
            // Prefer the exact bound instance; fall back to any matching template in equipment.
            var item = defib;
            if (item == null || !AllyUtil.IsDefibrillator(item))
            {
                item = local.Inventory
                    .GetPlayerItems(EPlayerItems.Equipment)
                    .FirstOrDefault(AllyUtil.IsDefibrillator);
            }

            if (item == null)
            {
                MedSuitePlugin.Log.LogWarning("[MedSuite:Defib] No defibrillator to consume.");
                return;
            }

            // Spend the single charge first so UI (1/1 -> 0/1) matches behaviour,
            // then discard — ThrowItem only drops loot in the world and leaves the item usable.
            if (item.TryGetItemComponent<ResourceComponent>(out var resource))
            {
                resource.Value = 0f;
            }

            var controller = local.InventoryController;
            var result = InteractionsHandlerClass.DiscardWithoutRestrictions(item, controller);
            if (!result.Succeeded)
            {
                MedSuitePlugin.Log.LogWarning(
                    $"[MedSuite:Defib] Discard failed for {item.Id}: {result.Error}"
                );
                return;
            }

            try
            {
                result.Value.RaiseEvents(controller, CommandStatus.Begin);
                result.Value.RaiseEvents(controller, CommandStatus.Succeed);
            }
            catch (Exception ex)
            {
                MedSuitePlugin.Log.LogWarning($"[MedSuite:Defib] RaiseEvents after discard: {ex.Message}");
            }

            try
            {
                controller.TryRunNetworkTransaction(result, null);
            }
            catch (Exception ex)
            {
                MedSuitePlugin.Log.LogWarning(
                    $"[MedSuite:Defib] TryRunNetworkTransaction after discard: {ex.Message}"
                );
            }

            MedSuitePlugin.DefibDebug($"Consumed defibrillator {item.Id} (resource spent + discarded).");
        }
        catch (Exception ex)
        {
            MedSuitePlugin.Log.LogError($"[MedSuite:Defib] Consume failed: {ex}");
        }
    }

    /// <summary>
    /// Fika downs are ragdolls: Player is disabled and missing from AllAlivePlayersList.
    /// </summary>
    private static bool TryFindFikaRevive(Player local, out Player? best, out Component? bestInteractable)
    {
        best = null;
        bestInteractable = null;

        if (!Singleton<GameWorld>.Instantiated)
        {
            return false;
        }

        var range = MedSuitePlugin.Defib.ReviveRange.Value;
        var bestDist = range;

        foreach (var iPlayer in Singleton<GameWorld>.Instance.RegisteredPlayers)
        {
            if (iPlayer is not Player player || player == null || player.IsYourPlayer)
            {
                continue;
            }

            var interactable = FindReviveInteractable(player);
            if (interactable == null)
            {
                continue;
            }

            // Fika only attaches ReviveInteractable to downed human ObservedPlayers.
            if (!AllyUtil.IsAlly(local, player) && !AllyUtil.IsFikaHumanTeammate(player))
            {
                continue;
            }

            var dist = Vector3.Distance(local.Position, player.Position);
            if (dist > bestDist)
            {
                continue;
            }

            bestDist = dist;
            best = player;
            bestInteractable = interactable;
        }

        if (bestInteractable == null)
        {
            MedSuitePlugin.DefibDebug(
                $"Fika revive: no ReviveInteractable within {range}m."
            );
            return false;
        }

        return true;
    }

    private static bool InvokeFikaStartRevive(Player local, Component interactable)
    {
        try
        {
            var owner = local.GetComponent<GamePlayerOwner>()
                ?? local.GetComponentInParent<GamePlayerOwner>()
                ?? local.gameObject.GetComponentInChildren<GamePlayerOwner>();
            if (owner == null)
            {
                MedSuitePlugin.DefibDebug("Fika revive: GamePlayerOwner missing.");
                return false;
            }

            var type = interactable.GetType();
            var getActions = AccessTools.Method(type, "GetActions", new[] { typeof(GamePlayerOwner) })
                ?? AccessTools.Method(type, "GetActions");
            if (getActions == null)
            {
                MedSuitePlugin.DefibDebug("Fika ReviveInteractable.GetActions not found.");
                return false;
            }

            // Sets _localPlayer / _owner; StartRevive NREs without this.
            getActions.Invoke(interactable, new object[] { owner });

            var start = AccessTools.Method(type, "StartRevive");
            if (start == null)
            {
                MedSuitePlugin.DefibDebug("Fika ReviveInteractable.StartRevive not found.");
                return false;
            }

            start.Invoke(interactable, null);
            return true;
        }
        catch (Exception ex)
        {
            MedSuitePlugin.Log.LogError($"[MedSuite:Defib] Fika StartRevive failed: {ex}");
            return false;
        }
    }

    private static Component? FindReviveInteractable(Player player)
    {
        try
        {
            var field = AccessTools.Field(player.GetType(), "_reviveInteractable");
            if (field?.GetValue(player) is Component fromField && fromField != null)
            {
                return fromField;
            }
        }
        catch
        {
            // ignore
        }

        try
        {
            var comps = player.gameObject.GetComponentsInChildren<Component>(true);
            foreach (var c in comps)
            {
                if (c != null && c.GetType().Name == "ReviveInteractable")
                {
                    return c;
                }
            }
        }
        catch
        {
            // ignore
        }

        return null;
    }
}
