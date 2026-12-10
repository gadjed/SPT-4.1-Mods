using MedSuite.Client.Healing;
using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.Communications;
using HarmonyLib;
using UnityEngine;

namespace MedSuite.Client.Defib;

/// <summary>
/// Safety net around Fika's native downed / revive flow for the local player.
///
/// Fika downs the player with <c>SetDamageCoeff(0)</c>, empty hands and movement locks, and undoes
/// all of it in <c>FikaPlayer.ToggleDowned(false)</c>. Two failure modes were seen in co-op:
///  * revived but still invulnerable (damage coefficient left at 0);
///  * revived with "broken hands" (cannot shoot, pick up or activate anything) — the hands
///    controller got stuck, typically when a heal was running at the moment of the down and
///    MedSuite's damage interrupt raced Fika's own hands switch.
///
/// After every local revive this guard re-checks the state a few times and repairs what is
/// still wrong. A manual hotkey runs the full repair (including hands) on demand.
/// </summary>
internal static class FikaReviveGuard
{
    private const float FirstCheckDelay = 1.5f;
    private const float CheckInterval = 2f;
    private const int CheckCount = 3;

    private static readonly Type? FikaPlayerType = AccessTools.TypeByName("Fika.Core.Main.Players.FikaPlayer");

    private static Type? _downedOwnerType;
    private static PropertyInfo? _downedProperty;

    private static float _nextCheckAt;
    private static int _checksLeft;

    public static bool FikaPresent => FikaPlayerType != null;

    public static MethodBase? ToggleDownedMethod =>
        FikaPlayerType == null ? null : AccessTools.Method(FikaPlayerType, "ToggleDowned", [typeof(bool)]);

    /// <summary>True while Fika keeps the player in its downed (bleeding out) state.</summary>
    public static bool IsDowned(Player? player)
    {
        var hc = player?.HealthController;
        if (hc == null)
        {
            return false;
        }

        try
        {
            var type = hc.GetType();
            if (type != _downedOwnerType)
            {
                _downedOwnerType = type;
                _downedProperty = AccessTools.Property(type, "Downed");
            }

            return _downedProperty?.GetValue(hc) is true;
        }
        catch
        {
            return false;
        }
    }

    public static void OnLocalDownedChanged(Player player, bool downed)
    {
        if (downed)
        {
            // Stop MedSuite healing logic from fighting Fika's switch to empty hands.
            HealingSession.End();
            _checksLeft = 0;
            Log($"Local player downed — healing session stopped.");
            return;
        }

        if (!MedSuitePlugin.ReviveSafety.Enabled.Value)
        {
            return;
        }

        _checksLeft = CheckCount;
        _nextCheckAt = Time.time + FirstCheckDelay;
        Log("Local player revived — post-revive checks scheduled.");
    }

    public static void Tick(Player local)
    {
        if (_checksLeft <= 0 || Time.time < _nextCheckAt)
        {
            return;
        }

        _checksLeft--;
        _nextCheckAt = Time.time + CheckInterval;

        // Hands are only touched on the last check, so Fika's own weapon re-equip has time to finish.
        Repair(local, manual: false, fixHands: _checksLeft == 0);
    }

    public static void Repair(Player? player, bool manual, bool fixHands)
    {
        if (player == null || !player.IsYourPlayer)
        {
            return;
        }

        if (!player.HealthController.IsAlive || IsDowned(player))
        {
            if (manual)
            {
                NotificationManager.DisplayWarningNotification("MedSuite: cannot repair while downed.");
            }

            return;
        }

        var fixes = new List<string>();

        try
        {
            var hc = player.ActiveHealthController;
            if (hc != null && hc.DamageCoeff < 0.99f)
            {
                hc.SetDamageCoeff(1f);
                fixes.Add("invulnerability");
            }
        }
        catch (Exception ex)
        {
            MedSuitePlugin.Log.LogWarning($"[MedSuite:Revive] Damage coeff check failed: {ex.Message}");
        }

        try
        {
            if (player.CharacterController is SimpleCharacterController controller && controller.IsMoveIgnored)
            {
                controller.IsMoveIgnored = false;
                fixes.Add("movement lock");
            }

            if (player.MovementContext.IsAxesIgnored)
            {
                player.MovementContext.IsAxesIgnored = false;
                fixes.Add("look lock");
            }
        }
        catch (Exception ex)
        {
            MedSuitePlugin.Log.LogWarning($"[MedSuite:Revive] Movement check failed: {ex.Message}");
        }

        if (fixHands)
        {
            try
            {
                var hands = player.HandsController;
                if (manual)
                {
                    HealingSession.End();
                    hands?.FastForwardCurrentState();
                    player.TrySetLastEquippedWeapon(true);
                    fixes.Add("hands reset");
                }
                else if (hands == null || hands is Player.EmptyHandsController)
                {
                    player.TrySetLastEquippedWeapon(true);
                    fixes.Add("empty hands");
                }
            }
            catch (Exception ex)
            {
                MedSuitePlugin.Log.LogWarning($"[MedSuite:Revive] Hands repair failed: {ex.Message}");
            }
        }

        if (fixes.Count == 0)
        {
            if (manual)
            {
                NotificationManager.DisplayMessageNotification("MedSuite: nothing to repair.");
            }

            return;
        }

        var summary = string.Join(", ", fixes);
        MedSuitePlugin.Log.LogWarning($"[MedSuite:Revive] Repaired after revive ({(manual ? "hotkey" : "auto")}): {summary}.");
        NotificationManager.DisplayMessageNotification(
            $"MedSuite repaired: {summary}",
            ENotificationDurationType.Default,
            ENotificationIconType.Alert,
            Color.yellow
        );
    }

    private static void Log(string message)
    {
        if (MedSuitePlugin.Defib.Debug.Value)
        {
            MedSuitePlugin.Log.LogInfo($"[MedSuite:Revive] {message}");
        }
    }
}
