namespace AutoKit;

public sealed class ModConfig
{
    /// <summary>Spare magazines for the weapon (the one already in the weapon counts).</summary>
    public int Magazines { get; set; } = 4;

    /// <summary>Ammo below this penetration is never used.</summary>
    public int MinPenetration { get; set; } = 10;

    /// <summary>Loose rounds put in the backpack on top of the loaded magazines.</summary>
    public int AmmoPackSize { get; set; } = 60;

    public int Grenades { get; set; } = 2;

    /// <summary>Bought magazines larger than this many cells are used only when nothing smaller exists.</summary>
    public int MaxMagazineCells { get; set; } = 2;

    /// <summary>Buy on the flea market too (traders are always used).</summary>
    public bool UseFlea { get; set; } = true;

    /// <summary>Repair worn gear whose durability is below this share of its current maximum.</summary>
    public double RepairThreshold { get; set; } = 0.95;

    /// <summary>Trader ids never used for buying or repair.</summary>
    public List<string> ExcludedTraders { get; set; } = new();

    /// <summary>Locale used for item names in messages.</summary>
    public string Locale { get; set; } = "ru";

    public bool Debug { get; set; } = false;
}
