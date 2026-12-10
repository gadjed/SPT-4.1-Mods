using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Utils;

namespace AutoKit;

internal sealed class KitException(string message) : Exception(message);

/// <summary>A top-level item of the kit with its children (root first) and where it goes.</summary>
internal sealed record KitPart(string Slot, List<Item> Items, KitEntry Entry);

/// <summary>
/// Hands out the kit inside one inventory operation: everything worn (except the pockets item,
/// the special slots and the secure container) and the pocket contents move to the stash, the
/// price is taken, and the kit is created in the equipment slots. The client applies all of it
/// from the operation's response. Pocket items of the kit go to the stash; the client then moves
/// them into the pockets, because the game cannot create new items inside the pockets.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class KitBuilder(
    ISptLogger<KitBuilder> logger,
    TemplateTable templateTable,
    ItemHelper itemHelper,
    InventoryHelper inventoryHelper,
    PaymentService paymentService,
    HttpResponseUtil httpResponseUtil,
    LocaleService localeService)
{
    /// <summary>Equipment slots that are emptied before the kit is put on.</summary>
    internal static readonly string[] WornSlots =
    [
        "FirstPrimaryWeapon", "SecondPrimaryWeapon", "Holster", "Scabbard", "Headwear", "Earpiece", "FaceCover",
        "Eyewear", "ArmorVest", "TacticalVest", "Backpack", "ArmBand",
    ];

    private Dictionary<string, string>? _locale;

    /// <summary>Price, contents and pocket layout for the client; Error is set when the config is broken.</summary>
    public KitInfo Describe()
    {
        var cfg = AutoKitMod.Config;
        try
        {
            var parts = Build();
            return new KitInfo
            {
                Ok = true,
                Price = cfg.Price,
                Summary = parts.Select(p => $"{SlotName(p)}: {Describe(p)}").ToList(),
                Pockets = parts.Where(p => p.Entry.Parent == "pockets")
                    .Select(p => new PocketItem { Tpl = p.Entry.Tpl, Grid = p.Entry.Slot, X = p.Entry.X ?? 0, Y = p.Entry.Y ?? 0, Vertical = IsVertical(p.Entry) })
                    .ToList(),
            };
        }
        catch (KitException ex)
        {
            return new KitInfo { Ok = false, Price = cfg.Price, Error = ex.Message };
        }
    }

    public ItemEventRouterResponse HandOut(PmcData pmc, MongoId sessionId, ItemEventRouterResponse output)
    {
        var cfg = AutoKitMod.Config;
        List<KitPart> parts;
        try
        {
            parts = Build();
        }
        catch (KitException ex)
        {
            return Refuse(output, $"Автосбор: {ex.Message}");
        }

        long roubles = Roubles(pmc);
        if (roubles < cfg.Price)
        {
            return Refuse(output, $"Автосбор: не вистачає грошей — треба {cfg.Price:N0} ₽, є {roubles:N0} ₽.");
        }

        var equipmentId = pmc.Inventory!.Equipment!.Value.ToString();
        var pocketsId = pmc.Inventory.Items!.FirstOrDefault(i => i.ParentId == equipmentId && i.SlotId == "Pockets")?.Id.ToString();
        if (pocketsId == null && parts.Any(p => p.Entry.Parent == "pockets"))
        {
            return Refuse(output, "Автосбор: у персонажа немає кишень.");
        }

        // Everything to the stash first: worn items, pocket contents, and the kit's pocket items.
        var worn = Worn(pmc, equipmentId, pocketsId);
        var kitToStash = parts.Where(p => p.Entry.Parent == "pockets").ToList();
        var toStash = worn.Concat(kitToStash.Select(p => p.Items)).ToList();
        if (toStash.Count > 0 && !inventoryHelper.CanPlaceItemsInInventory(sessionId, toStash))
        {
            return Refuse(output, "Автосбор: у схроні немає місця, щоб зняти спорядження. Не вміщується: " +
                                  NotFitting(sessionId, toStash) + ". Гроші не списано, нічого не змінено.");
        }

        paymentService.AddPaymentToOutput(pmc, Money.ROUBLES, cfg.Price, sessionId, output, null);
        if (output.Warnings is { Count: > 0 })
        {
            Log($"[AutoKit] Payment refused: {string.Join("; ", output.Warnings.Select(w => w.ErrorMessage))}");
            return output;
        }

        // The payment may have spent money inside worn containers: collect them again.
        worn = Worn(pmc, equipmentId, pocketsId);
        var changes = output.ProfileChanges[sessionId].Items!;
        var foundInRaid = new Dictionary<string, bool?>();
        foreach (var tree in worn)
        {
            foreach (var item in tree)
            {
                foundInRaid[item.Id.ToString()] = item.Upd?.SpawnedInSession;
                pmc.Inventory.Items.Remove(item);
            }

            // Removed and re-added with the same ids, so insurance and quick slots stay valid.
            changes.DeletedItems!.Add(new DeletedItem { Id = tree[0].Id });
        }

        var stashTrees = worn.Concat(kitToStash.Select(p => p.Items)).ToList();
        if (stashTrees.Count > 0)
        {
            inventoryHelper.AddItemsToStash(sessionId, new AddItemsDirectRequest
            {
                ItemsWithModsToAdd = stashTrees,
                FoundInRaid = false,
                UseSortingTable = false,
            }, pmc, output);
            if (output.Warnings is { Count: > 0 })
            {
                logger.Error($"[AutoKit] Moving to the stash failed after payment: {string.Join("; ", output.Warnings.Select(w => w.ErrorMessage))}");
                return output;
            }

            // AddItemsToStash marks everything as not found in raid; give the moved items theirs back.
            foreach (var item in pmc.Inventory.Items.Where(i => foundInRaid.ContainsKey(i.Id.ToString())))
            {
                item.Upd ??= new Upd();
                item.Upd.SpawnedInSession = foundInRaid[item.Id.ToString()];
            }
        }

        foreach (var part in parts.Where(p => p.Entry.Parent == "equipment"))
        {
            part.Items[0].ParentId = equipmentId;
            part.Items[0].SlotId = part.Slot;
            part.Items[0].Location = null;
            pmc.Inventory.Items.AddRange(part.Items);
            changes.NewItems!.AddRange(part.Items);
        }

        if (cfg.LogKit)
        {
            logger.Info($"[AutoKit] Kit handed out for {cfg.Price:N0} ₽. Moved to the stash: " +
                        (worn.Count == 0 ? "nothing" : string.Join(", ", worn.Select(t => Name(t[0].Template)))) + ".");
        }

        return output;
    }

    /// <summary>Trees of everything worn in WornSlots and in the pocket grids (special slots excluded).</summary>
    private static List<List<Item>> Worn(PmcData pmc, string equipmentId, string? pocketsId)
    {
        var items = pmc.Inventory!.Items!;
        var roots = items.Where(i =>
                (i.ParentId == equipmentId && WornSlots.Contains(i.SlotId))
                || (pocketsId != null && i.ParentId == pocketsId && i.SlotId != null && i.SlotId.StartsWith("pocket", StringComparison.Ordinal)))
            .ToList();
        return roots.Select(r => WithChildren(items, r)).ToList();
    }

    private static List<Item> WithChildren(List<Item> items, Item root)
    {
        var result = new List<Item> { root };
        for (int i = 0; i < result.Count; i++)
        {
            var id = result[i].Id.ToString();
            result.AddRange(items.Where(c => c.ParentId == id));
        }

        return result;
    }

    /// <summary>Names the first item that no longer fits, adding items one by one, and the rest after it.</summary>
    private string NotFitting(MongoId sessionId, List<List<Item>> trees)
    {
        for (int n = 1; n <= trees.Count; n++)
        {
            if (!inventoryHelper.CanPlaceItemsInInventory(sessionId, trees.Take(n)))
            {
                return string.Join(", ", trees.Skip(n - 1).Select(t => Name(t[0].Template)));
            }
        }

        return "?";
    }

    private ItemEventRouterResponse Refuse(ItemEventRouterResponse output, string message)
    {
        Log($"[AutoKit] Refused: {message}");
        return httpResponseUtil.AppendErrorToOutput(output, message);
    }

    private void Log(string message)
    {
        if (AutoKitMod.Config.LogKit)
        {
            logger.Info(message);
        }
    }

    // ------------------------------------------------------------------ building

    private List<KitPart> Build()
    {
        var entries = AutoKitMod.Config.Kit;
        if (entries.Count == 0)
        {
            throw new KitException("набір порожній (Kit у config.json).");
        }

        var byId = new Dictionary<string, KitEntry>();
        foreach (var e in entries)
        {
            if (string.IsNullOrEmpty(e.Id) || !byId.TryAdd(e.Id, e))
            {
                throw new KitException($"порожній або повторний Id «{e.Id}» у Kit.");
            }
        }

        var newIds = entries.ToDictionary(e => e.Id, _ => new MongoId().ToString());
        var items = new Dictionary<string, Item>();
        foreach (var e in entries)
        {
            bool top = e.Parent is "equipment" or "pockets";
            var template = Template(e.Tpl, e.Id);
            if (!top)
            {
                if (!byId.TryGetValue(e.Parent, out var parent))
                {
                    throw new KitException($"{e.Id}: батьківський предмет «{e.Parent}» не знайдено.");
                }

                CheckFits(e, parent);
            }

            var upd = itemHelper.GenerateUpdForItem(template);
            upd.SpawnedInSession = null;
            if (e.Count.HasValue)
            {
                upd.StackObjectsCount = e.Count.Value;
            }

            if (e.FireMode != null)
            {
                upd.FireMode = new UpdFireMode { FireMode = e.FireMode };
            }

            if (e.On.HasValue)
            {
                upd.Togglable = new UpdTogglable { On = e.On.Value };
            }

            object? location = null;
            if (e.Slot == "cartridges")
            {
                location = 0;
            }
            else if (e.X.HasValue && e.Y.HasValue)
            {
                location = new ItemLocation { X = e.X, Y = e.Y, R = IsVertical(e) ? ItemRotation.Vertical : ItemRotation.Horizontal, IsSearched = true };
            }

            items[e.Id] = new Item
            {
                Id = newIds[e.Id],
                Template = template.Id,
                ParentId = top ? null : newIds[e.Parent],
                SlotId = top ? null : e.Slot,
                Location = top ? null : location,
                Upd = upd,
            };
        }

        var parts = new List<KitPart>();
        foreach (var e in entries.Where(e => e.Parent is "equipment" or "pockets"))
        {
            if (e.Parent == "equipment" && !WornSlots.Contains(e.Slot))
            {
                throw new KitException($"{e.Id}: слот «{e.Slot}» не підтримується (лише {string.Join(", ", WornSlots)}).");
            }

            if (e.Parent == "pockets" && (!e.Slot.StartsWith("pocket", StringComparison.Ordinal) || !e.X.HasValue || !e.Y.HasValue))
            {
                throw new KitException($"{e.Id}: для кишень потрібні Slot pocket1..4 та X/Y.");
            }

            var tree = new List<Item> { items[e.Id] };
            for (int i = 0; i < tree.Count; i++)
            {
                var id = tree[i].Id.ToString();
                tree.AddRange(items.Values.Where(c => c.ParentId == id));
            }

            parts.Add(new KitPart(e.Slot, tree, e));
        }

        var dup = parts.Where(p => p.Entry.Parent == "equipment").GroupBy(p => p.Slot).FirstOrDefault(g => g.Count() > 1);
        if (dup != null)
        {
            throw new KitException($"два предмети в слоті {dup.Key}.");
        }

        if (AutoKitMod.Config.LogVerbose)
        {
            foreach (var part in parts)
            {
                logger.Info($"[AutoKit] {part.Entry.Parent}/{part.Slot}: {string.Join(", ", part.Items.Select(i => $"{Name(i.Template)}@{i.SlotId}"))}");
            }
        }

        return parts;
    }

    /// <summary>Checks a child entry against its parent's slot filter or grid list.</summary>
    private void CheckFits(KitEntry e, KitEntry parent)
    {
        var p = Template(parent.Tpl, parent.Id).Properties;
        if (e.Slot == "cartridges")
        {
            var c = p?.Cartridges?.FirstOrDefault();
            if (!FilterAccepts(c?.Properties?.Filters?.FirstOrDefault()?.Filter, e.Tpl))
            {
                throw new KitException($"{Name(e.Tpl)} не заряджаються в {Name(parent.Tpl)}.");
            }

            return;
        }

        var slot = p?.Slots?.FirstOrDefault(s => s.Name == e.Slot);
        if (slot != null)
        {
            if (!FilterAccepts(slot.Properties?.Filters?.FirstOrDefault()?.Filter, e.Tpl))
            {
                throw new KitException($"{Name(e.Tpl)} не ставиться в слот {e.Slot} предмета {Name(parent.Tpl)}.");
            }

            return;
        }

        if (p?.Grids?.Any(g => g.Name == e.Slot) == true)
        {
            if (!e.X.HasValue || !e.Y.HasValue)
            {
                throw new KitException($"{e.Id}: для {Name(e.Tpl)} у {Name(parent.Tpl)} потрібні X/Y.");
            }

            return;
        }

        throw new KitException($"у {Name(parent.Tpl)} немає слота чи комірки «{e.Slot}» (для {Name(e.Tpl)}).");
    }

    private bool FilterAccepts(HashSet<MongoId>? filter, string tpl)
    {
        return filter != null && (filter.Contains(tpl) || filter.Any(f => itemHelper.IsOfBaseclass(tpl, f)));
    }

    private static bool IsVertical(KitEntry e) => string.Equals(e.R, "Vertical", StringComparison.OrdinalIgnoreCase);

    private static string SlotName(KitPart p)
    {
        return p.Entry.Parent == "pockets"
            ? "Кишеня"
            : p.Slot switch
            {
                "FirstPrimaryWeapon" => "Зброя",
                "SecondPrimaryWeapon" => "Друга зброя",
                "Holster" => "Пістолет",
                "Scabbard" => "Ніж",
                "Headwear" => "Шолом",
                "Earpiece" => "Навушники",
                "FaceCover" => "Маска",
                "Eyewear" => "Окуляри",
                "ArmorVest" => "Бронежилет",
                "TacticalVest" => "Розгрузка",
                "Backpack" => "Рюкзак",
                "ArmBand" => "Пов'язка",
                _ => p.Slot,
            };
    }

    /// <summary>Root name plus its scope / NVG / magazine, or the counted contents of a container.</summary>
    private string Describe(KitPart p)
    {
        var root = Name(p.Items[0].Template);
        var rootId = p.Items[0].Id.ToString();
        var direct = p.Items.Where(i => i.ParentId == rootId && i.SlotId != "cartridges").ToList();
        if (!direct.Any(i => i.Location is ItemLocation))
        {
            var mods = new List<string>();
            foreach (var i in direct.Where(i => i.SlotId is "mod_scope" or "mod_nvg" or "mod_magazine"))
            {
                var inner = p.Items.FirstOrDefault(c => c.ParentId == i.Id.ToString() && c.SlotId == "mod_scope");
                mods.Add(Name((inner ?? i).Template));
            }

            return mods.Count == 0 ? root : $"{root} + {string.Join(", ", mods)}";
        }

        var counted = direct.GroupBy(i => i.Template).Select(g =>
        {
            bool stacks = g.All(i => i.Upd?.StackObjectsCount is > 1);
            long n = stacks ? (long)g.Sum(i => i.Upd!.StackObjectsCount!.Value) : g.Count();
            return $"{n}× {Name(g.Key)}";
        });
        return $"{root} ({string.Join(", ", counted)})";
    }

    private static long Roubles(PmcData pmc)
    {
        return (long)pmc.Inventory!.Items!
            .Where(i => i.Template == Money.ROUBLES)
            .Sum(i => i.Upd?.StackObjectsCount ?? 1);
    }

    private TemplateItem Template(string tpl, string what)
    {
        if (!MongoId.IsValidMongoId(tpl))
        {
            throw new KitException($"{what}: «{tpl}» не схоже на id предмета (перевірте config.json).");
        }

        return templateTable.Items.TryGetValue(new MongoId(tpl), out var t)
            ? t
            : throw new KitException($"{what}: шаблон {tpl} не знайдено в базі (перевірте config.json).");
    }

    internal string Name(MongoId tpl)
    {
        try
        {
            _locale ??= localeService.GetLocaleDb("ru");
        }
        catch
        {
            _locale = new Dictionary<string, string>();
        }

        return _locale.TryGetValue($"{tpl} ShortName", out var n) && !string.IsNullOrWhiteSpace(n) ? n : tpl.ToString();
    }

    internal string Name(string tpl) => MongoId.IsValidMongoId(tpl) ? Name(new MongoId(tpl)) : tpl;
}

public sealed class KitInfo
{
    public bool Ok { get; set; }

    public int Price { get; set; }

    public string? Error { get; set; }

    public List<string> Summary { get; set; } = new();

    /// <summary>Kit items the client moves from the stash into the pockets after the operation.</summary>
    public List<PocketItem> Pockets { get; set; } = new();
}

public sealed class PocketItem
{
    public string Tpl { get; set; } = "";

    public string Grid { get; set; } = "";

    public int X { get; set; }

    public int Y { get; set; }

    public bool Vertical { get; set; }
}
