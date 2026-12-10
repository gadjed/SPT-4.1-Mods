using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using Newtonsoft.Json;
using SPT.Common.Http;

namespace AutoKit.Client;

/// <summary>
/// Hands out the fixed kit: asks the server for its price and contents, asks the player to
/// confirm, then sends one inventory operation. The server takes the money and creates the kit
/// in that operation's response, which the game applies to the inventory itself.
/// </summary>
internal static class AutoKitService
{
    private const string Roubles = "5449016a4bdc2d6f028b456f";

    private static bool _busy;

    public static bool IsBusy => _busy;

    public static async Task Run(InventoryController ic)
    {
        if (_busy)
        {
            return;
        }

        if (Singleton<AbstractGame>.Instance is { InRaid: true })
        {
            Notify("Автосбор недоступний у рейді.", true);
            return;
        }

        _busy = true;
        AutoKitButton.SetInteractable(false);
        try
        {
            Log("Asking the server for the kit.");
            var info = await GetInfo();
            if (!info.Ok)
            {
                Fail($"сервер не може видати набір: {info.Error}");
                return;
            }

            Verbose($"Kit: {info.Price} RUB — {string.Join(" | ", info.Summary)}");
            long have = OwnedItems(ic).Where(i => i.StringTemplateId == Roubles).Sum(i => (long)i.StackObjectsCount);
            if (have < info.Price)
            {
                Fail($"не вистачає грошей — треба {info.Price:N0} ₽, є {have:N0} ₽.");
                return;
            }

            if (AutoKitPlugin.Confirm.Value && !await Confirm(info))
            {
                Log("Cancelled by the player.");
                return;
            }

            var before = new HashSet<string>(OwnedItems(ic).Select(i => i.Id.ToString()));
            Log("Sending the AutoKitPreset operation.");
            var result = await SendOperation();
            if (!result.Succeed)
            {
                Fail($"сервер відмовив: {result.Error}");
                return;
            }

            Log("Kit handed out; worn items moved to the stash.");
            await FillPockets(ic, info, before);
            Notify($"Автосбор: набір видано, списано {info.Price:N0} ₽. Зняте спорядження — у схроні.", false);
        }
        catch (Exception ex)
        {
            AutoKitPlugin.Log.LogError($"[AutoKit] Failed: {ex}");
            Fail(ex.Message + " (деталі в лозі BepInEx)");
        }
        finally
        {
            _busy = false;
            AutoKitButton.SetInteractable(true);
        }
    }

    private static async Task<KitInfo> GetInfo()
    {
        string json;
        try
        {
            json = await RequestHandler.GetJsonAsync("/autokit/info");
        }
        catch (Exception ex)
        {
            AutoKitPlugin.Log.LogError($"[AutoKit] /autokit/info failed: {ex}");
            return new KitInfo { Ok = false, Error = "немає відповіді. Чи встановлена серверна частина мода?" };
        }

        Verbose($"/autokit/info: {json}");
        try
        {
            return JsonConvert.DeserializeObject<KitInfo>(json) ?? new KitInfo { Ok = false, Error = "порожня відповідь." };
        }
        catch (Exception ex)
        {
            AutoKitPlugin.Log.LogError($"[AutoKit] Bad /autokit/info JSON: {ex.Message}\n{json}");
            return new KitInfo { Ok = false, Error = "некоректна відповідь. Чи встановлена серверна частина мода?" };
        }
    }

    private static Task<bool> Confirm(KitInfo info)
    {
        var text = $"Видати набір за {info.Price:N0} ₽?\n\n" + string.Join("\n", info.Summary.Select(s => "• " + s)) +
                   "\n\nУсе вдягнене й уміст кишень (крім спецслотів і підсумка) буде знято в схрон.";
        var ui = ItemUiContext.Instance;
        if (ui == null)
        {
            return Task.FromResult(true);
        }

        return ui.ShowMessageWindow(out _, text, "Автосбор");
    }

    private static Task<IResult> SendOperation()
    {
        var session = Singleton<ClientApplication<IEftSession>>.Instance?.GetClientBackEndSession()
                      ?? throw new InvalidOperationException("немає з'єднання з сервером.");
        var done = new TaskCompletionSource<IResult>();
        session.SendOperationRightNow(new AutoKitPresetOperation(), r => done.TrySetResult(r));
        return done.Task;
    }

    /// <summary>
    /// The game can only create new items in the stash or the equipment slots, so the kit's pocket
    /// items arrive in the stash; move them to their pocket cells.
    /// </summary>
    private static async Task FillPockets(InventoryController ic, KitInfo info, HashSet<string> before)
    {
        if (info.Pockets.Count == 0)
        {
            return;
        }

        var stash = ic.Inventory.Stash;
        var pockets = ic.Inventory.Equipment.GetSlot(EquipmentSlot.Pockets).ContainedItem as CompoundItem;
        if (stash == null || pockets == null)
        {
            throw new InvalidOperationException("немає схрону або кишень.");
        }

        // The operation's changes are applied when its response arrives; give them a moment.
        var fresh = new List<Item>();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            fresh = stash.GetAllItems().Where(i => i.Parent?.Container?.ParentItem == stash && !before.Contains(i.Id.ToString())).ToList();
            if (fresh.Count >= info.Pockets.Count)
            {
                break;
            }

            await Task.Delay(100);
        }

        foreach (var pocket in info.Pockets)
        {
            var item = fresh.FirstOrDefault(i => i.StringTemplateId == pocket.Tpl);
            if (item == null)
            {
                Fail($"не знайшов у схроні {pocket.Tpl} для кишені {pocket.Grid}; решта набору видана.");
                continue;
            }

            fresh.Remove(item);
            var grid = pockets.Grids.FirstOrDefault(g => g.ID == pocket.Grid);
            if (grid == null)
            {
                Fail($"у кишенях немає комірки {pocket.Grid}; {Name(item)} лишився в схроні.");
                continue;
            }

            var address = grid.CreateItemAddress(new LocationInGrid(pocket.X, pocket.Y, pocket.Vertical ? ItemRotation.Vertical : ItemRotation.Horizontal));
            var op = ItemManipulator.Move(item, address, ic, true);
            if (op.Failed)
            {
                Fail($"не вдалося покласти {Name(item)} у кишеню {pocket.Grid}: {op.Error}; він лишився в схроні.");
                continue;
            }

            var moved = await ic.TryRunNetworkTransaction(op);
            if (!moved.Succeed)
            {
                Fail($"не вдалося покласти {Name(item)} у кишеню {pocket.Grid}: {moved.Error}; він лишився в схроні.");
                continue;
            }

            Verbose($"{Name(item)} -> {pocket.Grid} ({pocket.X},{pocket.Y}).");
        }
    }

    private static string Name(Item item)
    {
        try
        {
            return item.ShortName.Localized();
        }
        catch
        {
            return item.StringTemplateId;
        }
    }

    private static IEnumerable<Item> OwnedItems(InventoryController ic)
    {
        var inventory = ic.Inventory;
        var all = inventory.Stash != null ? inventory.Stash.GetAllItems() : Enumerable.Empty<Item>();
        return all.Concat(inventory.Equipment.GetAllItems());
    }

    private static void Fail(string message)
    {
        AutoKitPlugin.Log.LogWarning($"[AutoKit] Stopped: {message}");
        Notify($"Автосбор: {message}", true);
    }

    private static void Log(string message)
    {
        if (AutoKitPlugin.Logging.Value != AutoKitLogLevel.Off)
        {
            AutoKitPlugin.Log.LogInfo($"[AutoKit] {message}");
        }
    }

    private static void Verbose(string message)
    {
        if (AutoKitPlugin.Logging.Value == AutoKitLogLevel.Verbose)
        {
            AutoKitPlugin.Log.LogInfo($"[AutoKit] {message}");
        }
    }

    private static void Notify(string message, bool warning)
    {
        if (warning)
        {
            NotificationManager.DisplayWarningNotification(message);
        }
        else
        {
            NotificationManager.DisplayMessageNotification(message);
        }
    }
}

/// <summary>Serialized into the inventory operation queue; the server routes it by Action.</summary>
internal sealed class AutoKitPresetOperation
{
    [JsonProperty("Action")]
    public string Action => "AutoKitPreset";
}

internal sealed class KitInfo
{
    public bool Ok { get; set; }

    public int Price { get; set; }

    public string? Error { get; set; }

    public List<string> Summary { get; set; } = new();

    public List<PocketItem> Pockets { get; set; } = new();
}

internal sealed class PocketItem
{
    public string Tpl { get; set; } = "";

    public string Grid { get; set; } = "";

    public int X { get; set; }

    public int Y { get; set; }

    public bool Vertical { get; set; }
}
