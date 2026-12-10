using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace ScavPopulation.Client;

/// <summary>
/// In-raid counter of alive AI: "PMC: X  |  Bots: Y" in the top-left corner (the overlay the
/// QuestingBots Continuous fork used to show). Read-only: it only counts players, never spawns.
/// </summary>
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class ScavPopulationClientPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "gadjed.scavpopulation.client";
    public const string PluginName = "Scav Population Overlay";
    public const string PluginVersion = "1.1.0";

    private const float RefreshSeconds = 0.5f;

    private ConfigEntry<bool> _show = null!;
    private ConfigEntry<int> _fontSize = null!;

    private readonly Dictionary<Type, Func<Player, bool>?> _observedAiReader = new();
    private GUIStyle? _style;
    private int _styleFontSize;
    private float _nextRefresh;
    private string _text = string.Empty;

    private void Awake()
    {
        _show = Config.Bind("1. Overlay", "Show Bot Population Overlay", true,
            "Show the number of alive PMC bots and all AI bots in the top-left corner during a raid.");
        _fontSize = Config.Bind("1. Overlay", "Font Size", 16,
            new ConfigDescription("Overlay text size.", new AcceptableValueRange<int>(10, 36)));
        Logger.LogInfo($"{PluginName} v{PluginVersion} loaded.");
    }

    private void Update()
    {
        if (!_show.Value || Time.unscaledTime < _nextRefresh)
        {
            return;
        }

        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        _text = BuildText();
    }

    private void OnGUI()
    {
        if (!_show.Value || string.IsNullOrEmpty(_text))
        {
            return;
        }

        if (_style == null || _styleFontSize != _fontSize.Value)
        {
            _style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = _fontSize.Value,
                richText = true,
            };
            _styleFontSize = _fontSize.Value;
        }

        var content = new GUIContent(_text);
        var size = _style.CalcSize(content);
        GUI.Box(new Rect(3, 3, size.x, size.y), content, _style);
    }

    private string BuildText()
    {
        try
        {
            if (!Singleton<GameWorld>.Instantiated)
            {
                return string.Empty;
            }

            var gameWorld = Singleton<GameWorld>.Instance;
            if (gameWorld == null || gameWorld is HideoutGameWorld || gameWorld.MainPlayer == null
                || gameWorld.AllAlivePlayersList == null)
            {
                return string.Empty;
            }

            var bots = 0;
            var pmcs = 0;
            foreach (var player in gameWorld.AllAlivePlayersList)
            {
                if (player == null || !IsAi(player))
                {
                    continue;
                }

                bots++;
                if (player.Side is EPlayerSide.Usec or EPlayerSide.Bear)
                {
                    pmcs++;
                }
            }

            return $"PMC: {pmcs}  |  Bots: {bots}";
        }
        catch (Exception ex)
        {
            Logger.LogDebug($"[ScavPopulation] overlay count failed: {ex.Message}");
            return string.Empty;
        }
    }

    /// <summary>Local bots are IsAI; on a Fika client, the host's bots are ObservedPlayers with IsObservedAI.</summary>
    private bool IsAi(Player player)
    {
        if (player.IsYourPlayer)
        {
            return false;
        }

        if (player.IsAI)
        {
            return true;
        }

        var type = player.GetType();
        if (!_observedAiReader.TryGetValue(type, out var reader))
        {
            // Fika 4.1: public field FikaPlayer.IsObservedAI; older builds exposed a property.
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var field = type.GetField("IsObservedAI", flags);
            var property = field == null ? type.GetProperty("IsObservedAI", flags) : null;
            reader = field != null
                ? p => field.GetValue(p) is true
                : property != null ? p => property.GetValue(p) is true : null;
            _observedAiReader[type] = reader;
        }

        return reader?.Invoke(player) == true;
    }
}
