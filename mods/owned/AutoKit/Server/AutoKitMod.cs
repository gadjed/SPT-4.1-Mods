using System.Reflection;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils;
using Path = System.IO.Path;

namespace AutoKit;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "gadjed.autokit";
    public string Name { get; init; } = "Auto Kit";
    public string Author { get; init; } = "gadjed";
    public List<string>? Contributors { get; init; } = null;
    public SemanticVersioning.Version Version { get; init; } = new("0.1.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.0");
    public List<string>? Incompatibilities { get; init; } = null;
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = null;
    public string? Url { get; init; } = "https://github.com/gadjed/Auto-kit-SPT-mod";
    public bool HasPrepatcher { get; init; } = false;
    public string License { get; init; } = "MIT";
}

[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class AutoKitMod(ISptLogger<AutoKitMod> logger, ModHelper modHelper) : IOnLoad
{
    public static ModConfig Config { get; private set; } = new();

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        if (File.Exists(Path.Combine(pathToMod, "config.json")))
        {
            Config = modHelper.GetJsonDataFromFile<ModConfig>(pathToMod, "config.json") ?? new ModConfig();
        }

        logger.Info($"[AutoKit] Loaded: {Config.Magazines} mags, pen >= {Config.MinPenetration}, flea {(Config.UseFlea ? "on" : "off")}.");
        return Task.CompletedTask;
    }
}

[Injectable]
public sealed class AutoKitRouter(JsonUtil jsonUtil, KitPlanner planner, ISptLogger<AutoKitRouter> logger)
    : StaticRouter(
        jsonUtil,
        [
            new RouteAction<PlanRequest>(
                "/autokit/plan",
                async (url, info, sessionId, output, ct) =>
                {
                    PlanResponse response;
                    try
                    {
                        response = planner.Build(sessionId, info?.Phase != "final", info?.WeaponId);
                    }
                    catch (Exception ex)
                    {
                        logger.Error($"[AutoKit] Planning failed: {ex}");
                        response = new PlanResponse { Ok = false, Errors = { "Помилка сервера при плануванні: " + ex.Message } };
                    }

                    return jsonUtil.Serialize(response) ?? "{}";
                }
            ),
        ]
    ) { }
