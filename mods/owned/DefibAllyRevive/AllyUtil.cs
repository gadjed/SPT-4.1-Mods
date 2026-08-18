using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace DefibAllyRevive;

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
            DefibAllyRevivePlugin.DefibrillatorTemplateId,
            StringComparison.Ordinal
        );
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

        if (IsFikaHumanTeammate(other))
        {
            return true;
        }

        if (GroupsMatch(local, other))
        {
            return true;
        }

        if (DefibAllyRevivePlugin.RequireSameGroup.Value)
        {
            return false;
        }

        if (!DefibAllyRevivePlugin.AllowSameSide.Value)
        {
            return false;
        }

        if (local.Side == EPlayerSide.Savage || other.Side == EPlayerSide.Savage)
        {
            return false;
        }

        return local.Side == other.Side;
    }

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
            // Older Fika.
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
