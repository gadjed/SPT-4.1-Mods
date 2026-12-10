using System.Reflection;
using HarmonyLib;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using Spectre.Console;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Services.InRaid;

namespace InsuranceControl.Patches;

/// <summary>
/// Captures a deep clone of PMC inventory at raid start for insurance content enrichment.
/// </summary>
public class SnapshotRaidInventoryPatch : AbstractPatch
{
    protected override MethodBase GetTargetMethod()
    {
        // SPT 4.1: StartLocalRaid became async (StartLocalRaidAsync). A postfix on an async method fires at
        // its first await, so hook the synchronous pre-raid inventory step it calls instead.
        return AccessTools.Method(typeof(LocationLifecycleService), "HandlePreRaidInventoryChecks");
    }

    [PatchPostfix]
    public static void Postfix(string playerSide, PmcData pmcData, MongoId sessionId)
    {
        // Insurance is PMC-only; scav raids use a different inventory.
        if (!string.Equals(playerSide, "pmc", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var cloner = InsuranceControlMod.Cloner;
        if (cloner is null)
        {
            return;
        }

        var items = pmcData?.Inventory?.Items;
        if (items is null || items.Count == 0)
        {
            return;
        }

        var clone = cloner.Clone(items);
        if (clone is null)
        {
            return;
        }

        RaidInventorySnapshot.Store(sessionId, clone);
        InsuranceControlMod.Logger?.LogWithColor(
            $"[InsuranceControl] Pre-raid inventory snapshot stored ({clone.Count} items).",
            Color.Aqua
        );
    }
}
