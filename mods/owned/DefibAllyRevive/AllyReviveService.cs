using System;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace DefibAllyRevive;

internal static class AllyReviveService
{
    private static bool _busy;

    public static bool TryStartReviveFromDefib(Player local, Item defib)
    {
        if (_busy || local == null || !DefibAllyRevivePlugin.Enabled.Value)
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

        var ally = AllyUtil.FindNearestDownedAlly(local, DefibAllyRevivePlugin.ReviveRange.Value);
        if (ally == null)
        {
            if (TryFindFikaRevive(local, out var fikaPlayer, out var interactable))
            {
                if (local.CurrentState is not IdleStateClass)
                {
                    NotificationManagerClass.DisplayWarningNotification("Stand still to revive.");
                    return true;
                }

                if (interactable != null && InvokeFikaStartRevive(local, interactable))
                {
                    if (DefibAllyRevivePlugin.ConsumeDefibrillator.Value)
                    {
                        ConsumeDefibrillator(local, defib);
                    }

                    DefibAllyRevivePlugin.DebugLog($"Started Fika revive on {fikaPlayer?.ProfileId}");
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

        var reviveTime = DefibAllyRevivePlugin.ReviveTime.Value;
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
                        DefibAllyRevivePlugin.DebugLog("Revive channel cancelled.");
                        return;
                    }

                    var target = Comfort.Common.Singleton<GameWorld>.Instance?.GetAlivePlayerByProfileID(allyId);
                    if (target == null || !AllyDownedTracker.IsDowned(allyId))
                    {
                        NotificationManagerClass.DisplayWarningNotification("Ally is no longer revivable.");
                        return;
                    }

                    ApplyRevive(target);

                    if (DefibAllyRevivePlugin.ConsumeDefibrillator.Value)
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
                    DefibAllyRevivePlugin.Log.LogError($"[DefibAllyRevive] Revive callback failed: {ex}");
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
            DefibAllyRevivePlugin.Log.LogError($"[DefibAllyRevive] Failed to start revive plant: {ex}");
            return true;
        }

        DefibAllyRevivePlugin.DebugLog($"Started revive channel on {allyId}");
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

        if (DefibAllyRevivePlugin.FullHealOnRevive.Value)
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
                DefibAllyRevivePlugin.Log.LogWarning("[DefibAllyRevive] No defibrillator to consume.");
                return;
            }

            local.InventoryController.ThrowItem(item, false, null);
            DefibAllyRevivePlugin.DebugLog($"Consumed defibrillator {item.Id}");
        }
        catch (Exception ex)
        {
            DefibAllyRevivePlugin.Log.LogError($"[DefibAllyRevive] Consume failed: {ex}");
        }
    }

    private static bool TryFindFikaRevive(Player local, out Player? best, out Component? bestInteractable)
    {
        best = null;
        bestInteractable = null;

        if (!Singleton<GameWorld>.Instantiated)
        {
            return false;
        }

        var range = DefibAllyRevivePlugin.ReviveRange.Value;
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
            DefibAllyRevivePlugin.DebugLog($"Fika revive: no ReviveInteractable within {range}m.");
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
                DefibAllyRevivePlugin.DebugLog("Fika revive: GamePlayerOwner missing.");
                return false;
            }

            var type = interactable.GetType();
            var getActions = AccessTools.Method(type, "GetActions", new[] { typeof(GamePlayerOwner) })
                ?? AccessTools.Method(type, "GetActions");
            if (getActions == null)
            {
                DefibAllyRevivePlugin.DebugLog("Fika ReviveInteractable.GetActions not found.");
                return false;
            }

            getActions.Invoke(interactable, new object[] { owner });

            var start = AccessTools.Method(type, "StartRevive");
            if (start == null)
            {
                DefibAllyRevivePlugin.DebugLog("Fika ReviveInteractable.StartRevive not found.");
                return false;
            }

            start.Invoke(interactable, null);
            return true;
        }
        catch (Exception ex)
        {
            DefibAllyRevivePlugin.Log.LogError($"[DefibAllyRevive] Fika StartRevive failed: {ex}");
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
