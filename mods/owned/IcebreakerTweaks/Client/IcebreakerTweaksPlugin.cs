using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace IcebreakerTweaks;

/// <summary>
/// Small fixes on top of Manimal's Icebreaker (4.1). Patches Icebreaker by name, so it has no
/// compile-time dependency and does nothing if Icebreaker is missing or renamed its types.
/// </summary>
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(IcebreakerGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class IcebreakerTweaksPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "gadjed.icebreakertweaks";
    public const string PluginName = "Icebreaker Tweaks";
    public const string PluginVersion = "1.0.0";

    private const string IcebreakerGuid = "com.manimal.icebreaker";
    private const string MapFareType = "Manimal.Icebreaker.IcebreakerMapFare";

    internal static ManualLogSource Log = null!;
    internal static ConfigEntry<bool> FreeCrossing = null!;

    private void Awake()
    {
        Log = Logger;

        FreeCrossing = Config.Bind(
            "1. Crossing",
            "Free Crossing",
            true,
            "Travel to Icebreaker without paying the smugglers (500,000 / 250,000 roubles or a Sudak-Tudak kit). Neither money nor the kit is taken."
        );

        var harmony = new Harmony(PluginGuid);
        var fareType = AccessTools.TypeByName(MapFareType);
        if (fareType == null)
        {
            Log.LogWarning($"[IcebreakerTweaks] {MapFareType} not found (Icebreaker missing or changed) — free crossing inactive.");
            return;
        }

        var patched = 0;
        patched += Patch(harmony, AccessTools.Method(fareType, "CostFor"), nameof(CostForPrefix));
        patched += Patch(harmony, AccessTools.Method(fareType, "Consume"), nameof(ConsumePrefix));
        Log.LogInfo($"[IcebreakerTweaks] v{PluginVersion} loaded: {patched}/2 fare patches applied.");
    }

    private static int Patch(Harmony harmony, MethodInfo? target, string prefixName)
    {
        if (target == null)
        {
            Log.LogWarning($"[IcebreakerTweaks] fare method for {prefixName} not found — skipped.");
            return 0;
        }

        try
        {
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(IcebreakerTweaksPlugin), prefixName));
            return 1;
        }
        catch (Exception ex)
        {
            Log.LogError($"[IcebreakerTweaks] patching {target.Name} failed: {ex.Message}");
            return 0;
        }
    }

    /// <summary>Ready gate and charge both read the price here: 0 lets everyone through.</summary>
    private static bool CostForPrefix(ref int __result)
    {
        if (!FreeCrossing.Value)
        {
            return true;
        }

        __result = 0;
        return false;
    }

    /// <summary>Skip the charge entirely, so a carried Sudak-Tudak kit is not used up either.</summary>
    private static bool ConsumePrefix()
    {
        return !FreeCrossing.Value;
    }
}
