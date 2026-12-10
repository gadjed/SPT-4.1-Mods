using System.Reflection;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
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
    InventoryService inventoryService,
    UpdaterService updaterService
) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var pathToMod = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        var configPath = Path.Combine(pathToMod, "config.json");
        var config = File.Exists(configPath)
            ? modHelper.GetJsonDataFromFile<ModConfig>(pathToMod, "config.json")
            : new ModConfig();

        if (config.RequireToken && string.IsNullOrWhiteSpace(config.AccessToken))
        {
            config.AccessToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
            TrySaveConfig(configPath, config);
            logger.Warning("[ModInventory] Generated a new access token and saved it to config.json.");
        }

        inventoryService.Initialize(pathToMod, config);
        logger.Success($"[ModInventory] Ready. Game root: {inventoryService.GameRoot}");
        logger.Info(config.RequireToken
            ? $"[ModInventory] Access token: {config.AccessToken} (already embedded in SPT-CoopUpdater.cmd)"
            : "[ModInventory] WARNING: requireToken is false — anyone who can reach the server can list and download mod files.");

        if (updaterService.IsConfigured)
        {
            try
            {
                var updaterPath = updaterService.WriteTo(pathToMod);
                logger.Success($"[ModInventory] Friend updater ready: {updaterPath} (send this file to your friends).");
            }
            catch (Exception ex)
            {
                logger.Error($"[ModInventory] Could not write {UpdaterService.FileName}: {ex.Message}");
            }
        }
        else
        {
            logger.Info("[ModInventory] Set \"publicAddress\" (public IP:port) in config.json to generate SPT-CoopUpdater.cmd for friends.");
        }

        // Warm the hash cache in the background so the first client check is fast.
        _ = Task.Run(async () =>
        {
            try
            {
                var (_, stats) = await inventoryService.BuildManifestAsync();
                logger.Info(
                    $"[ModInventory] Indexed {stats.Files} files ({stats.Bytes / 1048576.0:F0} MB) in {stats.Elapsed.TotalSeconds:F1}s."
                );
            }
            catch (Exception ex)
            {
                logger.Error($"[ModInventory] Initial index failed: {ex.Message}");
            }
        });

        return Task.CompletedTask;
    }

    private void TrySaveConfig(string configPath, ModConfig config)
    {
        try
        {
            var json = JsonSerializer.Serialize(config, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            });
            File.WriteAllText(configPath, json + Environment.NewLine);
        }
        catch (Exception ex)
        {
            logger.Warning($"[ModInventory] Could not save config.json: {ex.Message}");
        }
    }
}
