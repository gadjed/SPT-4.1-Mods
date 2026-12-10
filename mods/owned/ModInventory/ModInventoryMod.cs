using System.Reflection;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using Path = System.IO.Path;

namespace ModInventory;

[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class ModInventoryMod(
    ISptLogger<ModInventoryMod> logger,
    ModHelper modHelper,
    InventoryService inventoryService
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        var configPath = Path.Combine(pathToMod, "config.json");
        var config = File.Exists(configPath)
            ? modHelper.GetJsonDataFromFile<ModConfig>(pathToMod, "config.json")
            : new ModConfig();

        inventoryService.Initialize(pathToMod, config);
        logger.Success($"[ModInventory] Ready. Game root: {inventoryService.GameRoot}");
        return Task.CompletedTask;
    }
}
