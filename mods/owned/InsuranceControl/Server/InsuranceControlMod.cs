using System.Reflection;
using InsuranceControl.Patches;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using Spectre.Console;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;
using Path = System.IO.Path;

namespace InsuranceControl;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "gadjed.insurancerefund";
    public string Name { get; init; } = "Insurance Control";
    public string Author { get; init; } = "gadjed";
    public List<string>? Contributors { get; init; } = null;
    public SemanticVersioning.Version Version { get; init; } = new("1.2.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.0");
    // Client-only InsureAllPrapor is replaced by InsuranceControl.Client (same package).
    public List<string>? Incompatibilities { get; init; } = null;
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = null;
    public string? Url { get; init; } = "https://github.com/gadjed/Insurance-refund-SPT-mod";
    public bool HasPrepatcher { get; init; } = false;
    public string License { get; init; } = "MIT";
}

[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class InsuranceControlMod(
    ISptLogger<InsuranceControlMod> logger,
    ModHelper modHelper,
    InsuranceConfig insuranceConfig,
    TradersTable tradersTable,
    ItemHelper itemHelper,
    ProfileHelper profileHelper,
    ICloner cloner
) : IOnLoad
{
    public static ModConfig Config { get; private set; } = new();
    public static ItemHelper ItemHelper { get; private set; } = null!;
    public static ProfileHelper ProfileHelper { get; private set; } = null!;
    public static ICloner Cloner { get; private set; } = null!;
    public static ISptLogger<InsuranceControlMod>? Logger { get; private set; }

    private static readonly Dictionary<string, MongoId> TraderIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Prapor"] = Traders.PRAPOR,
        ["Therapist"] = Traders.THERAPIST,
        [Traders.PRAPOR.ToString()] = Traders.PRAPOR,
        [Traders.THERAPIST.ToString()] = Traders.THERAPIST,
    };

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        ItemHelper = itemHelper;
        ProfileHelper = profileHelper;
        Cloner = cloner;
        Logger = logger;

        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        var configPath = Path.Combine(pathToMod, "config.json");
        Config = File.Exists(configPath)
            ? modHelper.GetJsonDataFromFile<ModConfig>(pathToMod, "config.json")
            : new ModConfig();

        ApplyInsuranceConfig(insuranceConfig);
        ApplyTraderReturnHours();
        EnableContentPatches();

        var effectiveReturn = Config.DebugReturnSeconds > 0
            ? Config.DebugReturnSeconds
            : Config.ReturnTimeOverrideSeconds;

        logger.Success(
            $"[InsuranceControl] Loaded v1.2.0. Return={effectiveReturn}s"
                + (Config.DebugReturnSeconds > 0 ? " (DEBUG)" : "")
                + $", MagsWithAmmo={Config.ReturnMagazinesWithAmmo}, "
                + $"ContainersWithContents={Config.ReturnContainersWithContents}."
        );

        return Task.CompletedTask;
    }

    private void ApplyInsuranceConfig(InsuranceConfig insurance)
    {
        var debugReturn = Config.DebugReturnSeconds > 0;
        var returnSeconds = debugReturn ? Config.DebugReturnSeconds : Config.ReturnTimeOverrideSeconds;
        insurance.ReturnTimeOverrideSeconds = Math.Max(0, returnSeconds);
        insurance.StorageTimeOverrideSeconds = Math.Max(0, Config.StorageTimeOverrideSeconds);
        insurance.SimulateItemsBeingTaken = Config.SimulateItemsBeingTaken;

        if (debugReturn)
        {
            // Poll often enough that a 60s debug return is not delayed by the interval.
            var poll = Config.RunIntervalSeconds > 0 ? Config.RunIntervalSeconds : 60;
            insurance.RunIntervalSeconds = Math.Min(poll, Math.Max(5, Config.DebugReturnSeconds / 3));
            logger.LogWithColor(
                $"[InsuranceControl] DEBUG fast return enabled: {Config.DebugReturnSeconds}s "
                    + $"(poll every {insurance.RunIntervalSeconds}s).",
                Color.Yellow
            );
        }
        else if (Config.RunIntervalSeconds > 0)
        {
            insurance.RunIntervalSeconds = Config.RunIntervalSeconds;
        }

        foreach (var (key, lostChance) in Config.LostChancePercent)
        {
            if (!TryResolveTraderId(key, out var traderId))
            {
                logger.Warning($"[InsuranceControl] Unknown trader in LostChancePercent: {key}");
                continue;
            }

            var clampedLost = Math.Clamp(lostChance, 0, 100);
            var returnChance = 100 - clampedLost;
            insurance.ReturnChancePercent[traderId] = returnChance;

            logger.LogWithColor(
                $"[InsuranceControl] {key}: lost chance {clampedLost}% (return chance {returnChance}%)",
                Color.Aqua
            );
        }
    }

    private void ApplyTraderReturnHours()
    {
        if (Config.DebugReturnSeconds > 0 || Config.ReturnTimeOverrideSeconds > 0)
        {
            if (Config.DebugReturnSeconds <= 0)
            {
                logger.LogWithColor(
                    $"[InsuranceControl] Using ReturnTimeOverrideSeconds={Config.ReturnTimeOverrideSeconds}; TraderReturnHours ignored.",
                    Color.Aqua
                );
            }

            return;
        }

        foreach (var (key, hours) in Config.TraderReturnHours)
        {
            if (!TryResolveTraderId(key, out var traderId))
            {
                logger.Warning($"[InsuranceControl] Unknown trader in TraderReturnHours: {key}");
                continue;
            }

            var trader = tradersTable.GetTrader(traderId);
            if (trader?.Base?.Insurance is null)
            {
                logger.Warning($"[InsuranceControl] Trader insurance settings missing: {key}");
                continue;
            }

            var min = (int)Math.Max(0, hours.Min);
            var max = (int)Math.Max(min, hours.Max);
            trader.Base.Insurance.MinReturnHour = min;
            trader.Base.Insurance.MaxReturnHour = max;

            logger.LogWithColor(
                $"[InsuranceControl] {key}: return window {min}-{max}h",
                Color.Aqua
            );
        }
    }

    private void EnableContentPatches()
    {
        var needEnrichment = Config.ReturnMagazinesWithAmmo || Config.ReturnContainersWithContents;
        if (!needEnrichment)
        {
            return;
        }

        // SPT 4.1: PatchManager reports init failures only via Console.WriteLine, which never reaches the
        // server log. Enable each patch directly (as Fika does) and log the outcome explicitly.
        EnablePatch(new SnapshotRaidInventoryPatch());
        EnablePatch(new EnrichLostInsuredItemsPatch());
    }

    private void EnablePatch(AbstractPatch patch)
    {
        var name = patch.GetType().Name;
        try
        {
            patch.Enable();
            var target = patch.TargetMethod;
            logger.LogWithColor(
                $"[InsuranceControl] Patch {name} -> {target?.DeclaringType?.Name}.{target?.Name} (active={patch.IsActive}).",
                Color.Aqua
            );
        }
        catch (Exception ex)
        {
            logger.Error($"[InsuranceControl] Patch {name} failed to enable: {ex}");
        }
    }

    private static bool TryResolveTraderId(string key, out MongoId traderId)
    {
        if (TraderIds.TryGetValue(key, out traderId))
        {
            return true;
        }

        if (MongoId.IsValidMongoId(key))
        {
            traderId = new MongoId(key);
            return true;
        }

        traderId = default;
        return false;
    }
}
