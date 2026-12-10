using MedSuite.Client;
using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace MedSuite.Client.Defib;

internal static class AllyUtil
{
    public static bool IsDefibrillator(Item? item)
    {
        if (item == null)
        {
            return false;
        }

        return string.Equals(
            item.TemplateId.ToString(),
            MedSuitePlugin.DefibrillatorTemplateId,
            StringComparison.Ordinal
        );
    }

    /// <summary>
    /// Remaining revive charges for UI. Server sets MaxResource=1; spent items show 0 until discarded.
    /// </summary>
    public static string GetDefibChargeDisplay(Item item)
    {
        if (item.TryGetItemComponent<ResourceComponent>(out var resource))
        {
            return Mathf.Max(0, Mathf.CeilToInt(resource.Value)).ToString();
        }

        return "1";
    }

    public static Player? GetLocalPlayer()
    {
        if (!Singleton<GameWorld>.Instantiated)
        {
            return null;
        }

        var main = Singleton<GameWorld>.Instance.MainPlayer;
        if (main != null && main.IsYourPlayer)
        {
            return main;
        }

        return GamePlayerOwner.MyPlayer;
    }

    public static bool IsAlly(Player local, Player other)
    {
        if (local == null || other == null || other.IsYourPlayer || ReferenceEquals(local, other))
        {
            return false;
        }

        // Human Fika teammates are downed and revived by Fika itself (fika.jsonc reviveConfig);
        // this module only handles AI allies.
        if (IsFikaHumanTeammate(other))
        {
            return false;
        }

        if (GroupsMatch(local, other))
        {
            return true;
        }

        if (MedSuitePlugin.Defib.RequireSameGroup.Value)
        {
            return false;
        }

        if (!MedSuitePlugin.Defib.AllowSameSide.Value)
        {
            return false;
        }

        if (local.Side == EPlayerSide.Savage || other.Side == EPlayerSide.Savage)
        {
            return false;
        }

        return local.Side == other.Side;
    }

    /// <summary>
    /// Remote Fika PMC (ObservedPlayer, not a synced bot). Fika does not use EFT squad GroupId.
    /// </summary>
    public static bool IsFikaHumanTeammate(Player other)
    {
        if (other == null || other.IsYourPlayer || other.IsAI)
        {
            return false;
        }

        var typeName = other.GetType().Name;
        if (typeName != "ObservedPlayer")
        {
            return false;
        }

        try
        {
            var aiProp = other.GetType().GetProperty("IsObservedAI");
            if (aiProp?.GetValue(other) is true)
            {
                return false;
            }
        }
        catch
        {
            // Property missing on older Fika — treat non-AI ObservedPlayer as a teammate.
        }

        return true;
    }

    public static bool GroupsMatch(Player local, Player other)
    {
        foreach (var localGroup in GetGroupIds(local))
        {
            if (string.IsNullOrEmpty(localGroup))
            {
                continue;
            }

            foreach (var otherGroup in GetGroupIds(other))
            {
                if (string.Equals(localGroup, otherGroup, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<string?> GetGroupIds(Player player)
    {
        yield return player.GroupId;
        yield return player.Profile?.Info?.GroupId;
        yield return player.Profile?.Info?.TeamId;
    }

    public static Player? FindNearestDownedAlly(Player local, float maxRange)
    {
        if (!Singleton<GameWorld>.Instantiated)
        {
            return null;
        }

        var world = Singleton<GameWorld>.Instance;
        Player? best = null;
        var bestDist = maxRange;

        void Consider(Player? player)
        {
            if (player == null || !AllyDownedTracker.IsDowned(player.ProfileId))
            {
                return;
            }

            if (!IsAlly(local, player))
            {
                return;
            }

            var dist = Vector3.Distance(local.Position, player.Position);
            if (dist <= bestDist)
            {
                bestDist = dist;
                best = player;
            }
        }

        foreach (var player in world.AllAlivePlayersList)
        {
            Consider(player);
        }

        foreach (var iPlayer in world.RegisteredPlayers)
        {
            if (iPlayer is Player player)
            {
                Consider(player);
            }
        }

        return best;
    }
}
