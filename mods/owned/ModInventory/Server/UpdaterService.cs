using System.Text;
using SPTarkov.DI.Annotations;
using Path = System.IO.Path;

namespace ModInventory;

/// <summary>
/// Produces the friend-side <c>SPT-CoopUpdater.cmd</c> from the embedded template,
/// with this server's public address, token and name filled in.
/// </summary>
[Injectable(InjectionType.Singleton)]
public class UpdaterService(InventoryService inventoryService)
{
    /// <summary>Bump when the template changes: clients compare it and update themselves.</summary>
    public const string UpdaterVersion = "1.0.0";

    public const string FileName = "SPT-CoopUpdater.cmd";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(inventoryService.Config.PublicAddress);

    public string Generate()
    {
        var config = inventoryService.Config;
        if (!IsConfigured)
        {
            throw new InvalidOperationException("publicAddress is not set in ModInventory config.json.");
        }

        using var stream = typeof(UpdaterService).Assembly.GetManifestResourceStream("ModInventory.SPT-CoopUpdater.template.cmd")
            ?? throw new InvalidOperationException("Updater template resource is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = reader.ReadToEnd()
            .Replace("__MODSYNC_VERSION__", UpdaterVersion)
            .Replace("__MODSYNC_HOST__", Escape(NormalizeAddress(config.PublicAddress)))
            .Replace("__MODSYNC_TOKEN__", Escape(config.AccessToken))
            .Replace("__MODSYNC_NAME__", Escape(string.IsNullOrWhiteSpace(config.ServerName) ? "Co-op server" : config.ServerName));

        // cmd.exe needs CRLF; no BOM or the batch header breaks.
        return text.Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    public string WriteTo(string folder)
    {
        var path = Path.Combine(folder, FileName);
        File.WriteAllText(path, Generate(), new UTF8Encoding(false));
        return path;
    }

    private static string NormalizeAddress(string address)
    {
        var a = address.Trim();
        foreach (var prefix in new[] { "https://", "http://" })
        {
            if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                a = a[prefix.Length..];
            }
        }

        a = a.TrimEnd('/');
        return a.Contains(':') ? a : a + ":6969";
    }

    // Values go inside single-quoted PowerShell strings.
    private static string Escape(string value) => value.Replace("'", "''");
}
