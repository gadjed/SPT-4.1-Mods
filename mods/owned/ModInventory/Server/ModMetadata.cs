using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Web;

namespace ModInventory;

public sealed record ModMetadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = "gadjed.modinventory";
    public string Name { get; init; } = "ModInventory";
    public string Author { get; init; } = "gadjed";
    public List<string>? Contributors { get; init; } = null;
    public SemanticVersioning.Version Version { get; init; } = new("0.3.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.0");
    public List<string>? Incompatibilities { get; init; } = null;
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = null;
    public string? Url { get; init; } = "https://github.com/gadjed/ModInventory-SPT-mod";
    public bool HasPrepatcher { get; init; } = false;
    public string License { get; init; } = "MIT";
    public string? WWWRootUrl { get; init; } = null;
    public string? HomePage { get; init; } = null;
    public string? HomePageDescription { get; init; } = null;
}
