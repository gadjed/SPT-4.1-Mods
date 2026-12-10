using System.Reflection;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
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
    public SemanticVersioning.Version Version { get; init; } = new("0.3.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.0");
    public List<string>? Incompatibilities { get; init; } = null;
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = null;
    public string? Url { get; init; } = "https://github.com/gadjed/Auto-kit-SPT-mod";
    public bool HasPrepatcher { get; init; } = false;
    public string License { get; init; } = "MIT";
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 1)]
public class AutoKitMod(ISptLogger<AutoKitMod> logger, ModHelper modHelper, KitBuilder builder) : IOnLoad
{
    public static ModConfig Config { get; private set; } = new();

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        if (File.Exists(Path.Combine(pathToMod, "config.json")))
        {
            Config = modHelper.GetJsonDataFromFile<ModConfig>(pathToMod, "config.json") ?? new ModConfig();
        }

        var info = builder.Describe();
        if (info.Ok)
        {
            logger.Info($"[AutoKit] Loaded: fixed kit for {Config.Price:N0} ₽ — {string.Join(" | ", info.Summary)}");
        }
        else
        {
            logger.Error($"[AutoKit] Kit config is broken, the button will refuse: {info.Error}");
        }

        return Task.CompletedTask;
    }
}

/// <summary>Price and contents for the client's confirmation.</summary>
[Injectable]
public sealed class AutoKitRouter(JsonUtil jsonUtil, KitBuilder builder)
    : StaticRouter(
        jsonUtil,
        [
            new RouteAction<EmptyRequestData>(
                "/autokit/info",
                async (url, info, sessionId, output, ct) => jsonUtil.Serialize(builder.Describe()) ?? "{}"
            ),
        ]
    ) { }

/// <summary>Request body of the "AutoKitPreset" inventory operation; it carries nothing but the action name.</summary>
public record AutoKitPresetRequest : BaseInteractionRequestData;

/// <summary>
/// The kit is handed out as an inventory operation so the payment and the new items travel in the
/// operation's response and the client applies them like a trader purchase.
/// </summary>
[Injectable]
public sealed class AutoKitItemEventRouter(KitBuilder builder)
    : ItemEventRouter(
        [
            new ItemRouteAction<AutoKitPresetRequest>(
                "AutoKitPreset",
                (url, pmcData, body, sessionId, output, ct) => ValueTask.FromResult(builder.HandOut(pmcData, sessionId, output))
            ),
        ]
    ) { }
