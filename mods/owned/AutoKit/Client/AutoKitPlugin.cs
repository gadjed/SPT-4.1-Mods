using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using AutoKit.Client.Patches;

namespace AutoKit.Client;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public class AutoKitPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "gadjed.autokit";
    public const string PluginName = "Auto Kit";
    public const string PluginVersion = "0.1.0";

    internal static ManualLogSource Log { get; private set; } = null!;

    public static ConfigEntry<bool> Enabled { get; private set; } = null!;
    public static ConfigEntry<string> ButtonLabel { get; private set; } = null!;
    public static ConfigEntry<ButtonPlacement> Placement { get; private set; } = null!;
    public static ConfigEntry<float> ButtonWidth { get; private set; } = null!;
    public static ConfigEntry<float> ButtonHeight { get; private set; } = null!;
    public static ConfigEntry<int> FontSize { get; private set; } = null!;
    public static ConfigEntry<float> Gap { get; private set; } = null!;
    public static ConfigEntry<bool> Debug { get; private set; } = null!;

    private void Awake()
    {
        Log = Logger;

        Enabled = Config.Bind("1. General", "Enabled", true, "Show the Auto Kit button in the stash.");
        ButtonLabel = Config.Bind("1. General", "ButtonLabel", "Автосбор", "Button caption.");
        Placement = Config.Bind("2. Button", "Placement", ButtonPlacement.RightOfInsureAll,
            "Where to put the button. Without Insurance Control it always goes above the tactical vest slot.");
        ButtonWidth = Config.Bind("2. Button", "Width", 140f, "Button width.");
        ButtonHeight = Config.Bind("2. Button", "Height", 24f, "Button height.");
        FontSize = Config.Bind("2. Button", "FontSize", 14, "Caption font size.");
        Gap = Config.Bind("2. Button", "Gap", 6f, "Gap to the neighbouring button or slot.");
        Debug = Config.Bind("3. Debug", "Debug", false, "Log every step to the BepInEx log.");

        new EquipmentTabShowPatch().Enable();
        new ContainersPanelShowPatch().Enable();
        new EquipmentTabHidePatch().Enable();
    }
}

public enum ButtonPlacement
{
    RightOfInsureAll,
    BelowInsureAll,
    LeftOfInsureAll,
}
