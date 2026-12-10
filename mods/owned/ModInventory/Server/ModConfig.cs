using System.Text.Json.Serialization;

namespace ModInventory;

public sealed class ModConfig
{
    /// <summary>Game-root relative folders that are listed and can be downloaded.</summary>
    [JsonPropertyName("scanRoots")]
    public List<string> ScanRoots { get; set; } =
    [
        "BepInEx/plugins",
        "BepInEx/patchers",
    ];

    /// <summary>
    /// Single game-root relative files outside the scan roots that mods need on the client,
    /// e.g. DynamicMaps puts Unity.VectorGraphics.dll into EscapeFromTarkov_Data/Managed.
    /// They are synced (added / updated) but never removed on the client.
    /// </summary>
    [JsonPropertyName("extraFiles")]
    public List<string> ExtraFiles { get; set; } =
    [
        "EscapeFromTarkov_Data/Managed/Unity.VectorGraphics.dll",
        "EscapeFromTarkov_Data/Managed/Unity.InternalAPIEngineBridge.003.dll",
    ];

    /// <summary>Top-level mod folders / DLL names (under a scan root) to hide completely.</summary>
    [JsonPropertyName("excludeModFolders")]
    public List<string> ExcludeModFolders { get; set; } = [];

    /// <summary>
    /// Glob patterns matched against the path relative to a scan root (and to the game root).
    /// <c>*</c> = any chars except '/', <c>**</c> = anything. Case-insensitive.
    /// Use for files a plugin rewrites at runtime, so clients never get them overwritten.
    /// </summary>
    [JsonPropertyName("excludePatterns")]
    public List<string> ExcludePatterns { get; set; } =
    [
        "**/*.log",
        "**/*.pdb",
        "**/desktop.ini",
        "**/Thumbs.db",
        "**/.DS_Store",
        "SAIN/EditorDefaults.json",
    ];

    /// <summary>Require <see cref="AccessToken"/> on every request.</summary>
    [JsonPropertyName("requireToken")]
    public bool RequireToken { get; set; } = true;

    /// <summary>Shared secret for clients. Generated on first start when empty.</summary>
    [JsonPropertyName("accessToken")]
    public string AccessToken { get; set; } = "";

    /// <summary>
    /// Address friends use to reach this server, "host:port" (public IP / DNS name and SPT port).
    /// When set, a ready-to-send <c>SPT-CoopUpdater.cmd</c> is written next to this config on start.
    /// </summary>
    [JsonPropertyName("publicAddress")]
    public string PublicAddress { get; set; } = "";

    /// <summary>Server name shown in the friend's SPT launcher.</summary>
    [JsonPropertyName("serverName")]
    public string ServerName { get; set; } = "Co-op server";
}
