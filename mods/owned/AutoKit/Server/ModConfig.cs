namespace AutoKit;

/// <summary>
/// The fixed kit "Автосбор" hands out: a snapshot of a worn loadout. Every entry is one item;
/// Parent is "equipment" (an equipment slot), "pockets" (a pocket grid) or the Id of another
/// entry. The ids here are local labels: every kit gets fresh item ids.
/// </summary>
public sealed class ModConfig
{
    /// <summary>Price in roubles, taken like a trader purchase.</summary>
    public int Price { get; set; } = 200000;

    public List<KitEntry> Kit { get; set; } = new();

    /// <summary>Server log: "Off", "Kit" (one line per kit handed out or refused) or "Verbose" (every item).</summary>
    public string Logging { get; set; } = "Kit";

    internal bool LogKit => !string.Equals(Logging, "Off", StringComparison.OrdinalIgnoreCase);

    internal bool LogVerbose => string.Equals(Logging, "Verbose", StringComparison.OrdinalIgnoreCase);
}

public sealed class KitEntry
{
    public string Id { get; set; } = "";

    /// <summary>Template id from SPT_Data/database/templates/items.json.</summary>
    public string Tpl { get; set; } = "";

    /// <summary>"equipment", "pockets" or the Id of another entry.</summary>
    public string Parent { get; set; } = "";

    /// <summary>Equipment slot, mod slot, grid name, or "cartridges" for rounds in a magazine.</summary>
    public string Slot { get; set; } = "";

    /// <summary>Position in a grid (rig, backpack, pockets).</summary>
    public int? X { get; set; }

    public int? Y { get; set; }

    /// <summary>"Horizontal" or "Vertical".</summary>
    public string? R { get; set; }

    /// <summary>Stack size: rounds in a magazine or a loose stack.</summary>
    public int? Count { get; set; }

    /// <summary>Weapon fire mode, e.g. "single" or "fullauto".</summary>
    public string? FireMode { get; set; }

    /// <summary>Togglable state, e.g. night vision flipped down (true) or up (false).</summary>
    public bool? On { get; set; }
}
