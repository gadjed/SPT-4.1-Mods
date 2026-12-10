using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using Newtonsoft.Json;
using SPT.Common.Http;

namespace AutoKit.Client;

/// <summary>
/// Runs one "auto kit": asks the server for a plan, buys what is missing, asks again (now
/// everything must be owned), then dresses, repairs, loads and packs. Stops at the first error.
/// </summary>
internal static class AutoKitService
{
    private static bool _busy;
    private static string _step = "";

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
        _step = "планування";
        int bought = 0;
        try
        {
            var plan = await GetPlan("buy");
            CheckMoney(ic, plan);

            var session = Session();
            foreach (var purchase in plan.Purchases)
            {
                _step = $"купівля: {purchase.Name} ×{purchase.Count}";
                await Buy(session, ic, purchase);
                bought++;
            }

            _step = "перевірка після покупки";
            var final = await GetPlan("final", plan.WeaponId);
            await Assemble(ic, session, final);

            Notify("Автосбор: готово.", false);
            Log($"Done. {string.Join(" | ", final.Summary)}");
        }
        catch (AutoKitException ex)
        {
            Fail(ex.Message, bought);
        }
        catch (Exception ex)
        {
            AutoKitPlugin.Log.LogError($"[AutoKit] Step '{_step}' failed: {ex}");
            Fail(ex.Message + " (деталі в лозі BepInEx)", bought);
        }
        finally
        {
            _busy = false;
            AutoKitButton.SetInteractable(true);
        }
    }

    private static void Fail(string message, int bought)
    {
        var note = bought > 0 ? " Уже куплене лишилося на складі." : "";
        AutoKitPlugin.Log.LogWarning($"[AutoKit] Stopped at '{_step}': {message}");
        Notify($"Автосбор зупинено ({_step}): {message}{note}", true);
    }

    // ---------------------------------------------------------------- plan

    private static async Task<PlanDto> GetPlan(string phase, string? weaponId = null)
    {
        string json;
        try
        {
            json = await RequestHandler.PostJsonAsync("/autokit/plan", JsonConvert.SerializeObject(new { phase, weaponId }));
        }
        catch (Exception ex)
        {
            throw new AutoKitException($"сервер не відповів ({ex.Message}). Чи встановлена серверна частина мода?");
        }

        PlanDto? plan = null;
        try
        {
            plan = JsonConvert.DeserializeObject<PlanDto>(json);
        }
        catch (Exception ex)
        {
            AutoKitPlugin.Log.LogError($"[AutoKit] Bad plan JSON: {ex.Message}\n{json}");
        }

        if (plan == null || (!plan.Ok && plan.Errors.Count == 0))
        {
            throw new AutoKitException("сервер повернув некоректну відповідь. Чи встановлена серверна частина мода?");
        }

        Log($"Plan '{phase}': {string.Join(" | ", plan.Summary)}");
        if (!plan.Ok)
        {
            throw new AutoKitException(string.Join("; ", plan.Errors));
        }

        return plan;
    }

    private static void CheckMoney(InventoryController ic, PlanDto plan)
    {
        foreach (var cost in plan.Cost)
        {
            long have = MoneyStacks(ic, cost.Key).Sum(s => (long)s.StackObjectsCount);
            if (have < cost.Value)
            {
                throw new AutoKitException($"не вистачає грошей: треба {cost.Value:N0}, є {have:N0} ({CurrencyName(cost.Key)}).");
            }
        }
    }

    // ---------------------------------------------------------------- buying

    private static IEftSession Session()
    {
        return Singleton<ClientApplication<IEftSession>>.Instance?.GetClientBackEndSession()
               ?? throw new AutoKitException("немає з'єднання з сервером.");
    }

    private static async Task Buy(IEftSession session, InventoryController ic, PurchaseDto purchase)
    {
        var payment = Pay(ic, purchase.Currency, purchase.Total);
        IResult result;
        if (purchase.Source == "trader")
        {
            var refs = payment.Select(p => new TradingItemReference { Item = p.Item, Count = p.Count }).ToArray();
            result = await session.ConfirmPurchase(purchase.TraderId, purchase.OfferId, purchase.Count, 0, refs);
        }
        else
        {
            var refs = payment.Select(p => new ItemReference
            {
                Id = p.Item.Id,
                TemplateId = p.Item.StringTemplateId,
                ExistingCount = p.Count,
                RequiredCount = p.Count,
            }).ToList();
            var commodities = new CommoditiesToPurchase
            {
                new CommodityToPurchase(new OfferReference(purchase.OfferId, purchase.Count), purchase.Count, refs),
            };

            var done = new TaskCompletionSource<IResult>();
            session.RagfairPurchaseOffers(commodities, r => done.TrySetResult(r));
            result = await done.Task;
        }

        if (!result.Succeed)
        {
            throw new AutoKitException($"сервер відмовив: {result.Error}");
        }
    }

    private static List<(Item Item, int Count)> Pay(InventoryController ic, string currency, long total)
    {
        var picks = new List<(Item, int)>();
        long left = total;
        foreach (var stack in MoneyStacks(ic, currency).OrderBy(s => s.StackObjectsCount))
        {
            if (left <= 0)
            {
                break;
            }

            int take = (int)Math.Min(stack.StackObjectsCount, left);
            picks.Add((stack, take));
            left -= take;
        }

        if (left > 0)
        {
            throw new AutoKitException($"не вистачає грошей ({CurrencyName(currency)}).");
        }

        return picks;
    }

    private static IEnumerable<Item> MoneyStacks(InventoryController ic, string currency)
    {
        return OwnedItems(ic).Where(i => i.StringTemplateId == currency && i.PinLockState != EItemPinLockState.Locked);
    }

    private static string CurrencyName(string tpl)
    {
        return tpl switch
        {
            "5696686a4bdc2da3298b456a" => "долари",
            "569668774bdc2da2298b4568" => "євро",
            _ => "рублі",
        };
    }

    // ---------------------------------------------------------------- assembling

    private static async Task Assemble(InventoryController ic, IEftSession session, PlanDto plan)
    {
        var inventory = ic.Inventory;
        var equipment = inventory.Equipment;

        foreach (var id in plan.Unequip)
        {
            var item = Find(ic, id);
            _step = $"зняти {Name(item)}";
            await Exec(ic, ItemManipulator.QuickFindAppropriatePlace(
                item, ic, new CompoundItem[] { inventory.Stash }, ItemManipulator.EMoveItemOrder.PrioritizeTargetsOrder, true));
        }

        if (!plan.WeaponEquipped && plan.WeaponId != null)
        {
            await Equip(ic, plan.WeaponId, EquipmentSlot.FirstPrimaryWeapon);
        }

        if (plan.ArmorId != null)
        {
            await Equip(ic, plan.ArmorId, EquipmentSlot.ArmorVest);
        }

        if (plan.RigId != null)
        {
            await Equip(ic, plan.RigId, EquipmentSlot.TacticalVest);
        }

        if (plan.BackpackId != null)
        {
            await Equip(ic, plan.BackpackId, EquipmentSlot.Backpack);
        }

        foreach (var repair in plan.Repairs)
        {
            _step = $"ремонт: {repair.Name} ({repair.TraderName})";
            var item = Find(ic, repair.ItemId);
            var result = await session.RepairItemsByTrader(repair.TraderId, new RepairItem(repair.ItemId, (float)repair.Amount));
            if (!result.Succeed)
            {
                throw new AutoKitException($"сервер відмовив: {result.Error}");
            }

            item.UpdateAttributes();
            item.RaiseRefreshEvent(true);
        }

        var ammoTpl = plan.AmmoTpl ?? throw new AutoKitException("план без набоїв.");
        var weapon = Find(ic, plan.WeaponId ?? "") as Weapon ?? throw new AutoKitException("зброю не знайдено.");
        var magazines = plan.MagazineIds
            .Select(id => Find(ic, id) as Magazine ?? throw new AutoKitException("магазин не знайдено."))
            .ToList();

        foreach (var magazine in magazines)
        {
            await Fill(ic, magazine, ammoTpl);
        }

        var rig = equipment.GetSlot(EquipmentSlot.TacticalVest).ContainedItem as CompoundItem;
        var pockets = equipment.GetSlot(EquipmentSlot.Pockets).ContainedItem as CompoundItem;
        var backpack = equipment.GetSlot(EquipmentSlot.Backpack).ContainedItem as CompoundItem;

        if (weapon.GetCurrentMagazine() == null && magazines.Count > 0)
        {
            var first = magazines[0];
            _step = $"вставити {Name(first)} у зброю";
            await Exec(ic, ItemManipulator.Move(first, weapon.GetMagazineSlot().CreateItemAddress(), ic, true));
        }

        foreach (var magazine in magazines.Where(m => !IsInside(m, weapon)))
        {
            await Place(ic, magazine, rig, pockets);
        }

        foreach (var id in plan.GrenadeIds.Concat(plan.MedIds))
        {
            await Place(ic, Find(ic, id), rig, pockets, backpack);
        }

        await PackAmmo(ic, ammoTpl, plan.AmmoPack, backpack);
    }

    private static async Task Equip(InventoryController ic, string itemId, EquipmentSlot slotType)
    {
        var item = Find(ic, itemId);
        var slot = ic.Inventory.Equipment.GetSlot(slotType);
        if (slot.ContainedItem == item)
        {
            return;
        }

        _step = $"вдягнути {Name(item)}";
        if (slot.ContainedItem != null)
        {
            throw new AutoKitException($"слот зайнятий: {Name(slot.ContainedItem)}.");
        }

        await Exec(ic, ItemManipulator.Move(item, slot.CreateItemAddress(), ic, true));
    }

    private static async Task Fill(InventoryController ic, Magazine magazine, string ammoTpl)
    {
        _step = $"зарядити {Name(magazine)}";
        if (magazine.Cartridges.Items.Any(a => a.StringTemplateId != ammoTpl))
        {
            var unload = await ic.UnloadMagazine(magazine, true);
            if (!unload.Succeed)
            {
                throw new AutoKitException($"не вдалося розрядити: {unload.Error}");
            }
        }

        while (magazine.Count < magazine.MaxCount)
        {
            var ammo = LooseAmmo(ic, ammoTpl, null).OrderBy(a => a.StackObjectsCount).FirstOrDefault()
                       ?? throw new AutoKitException("не вистачає набоїв.");
            int before = magazine.Count;
            var result = await ic.LoadMagazine(ammo, magazine, magazine.MaxCount - magazine.Count);
            if (!result.Succeed)
            {
                throw new AutoKitException($"не вдалося зарядити: {result.Error}");
            }

            if (magazine.Count == before)
            {
                throw new AutoKitException("набої не заряджаються в цей магазин.");
            }
        }
    }

    private static async Task Place(InventoryController ic, Item item, params CompoundItem?[] targets)
    {
        var usable = targets.Where(t => t != null).Cast<CompoundItem>().ToArray();
        if (usable.Any(t => IsInside(item, t)))
        {
            return;
        }

        _step = $"покласти {Name(item)}";
        var op = ItemManipulator.QuickFindAppropriatePlace(item, ic, usable, ItemManipulator.EMoveItemOrder.PrioritizeTargetsOrder, true);
        if (op.Failed)
        {
            throw new AutoKitException("немає місця в розгрузці, кишенях чи рюкзаку.");
        }

        await Exec(ic, op);
    }

    private static async Task PackAmmo(InventoryController ic, string ammoTpl, int amount, CompoundItem? backpack)
    {
        if (amount <= 0)
        {
            return;
        }

        if (backpack == null)
        {
            throw new AutoKitException("немає рюкзака для пачки набоїв.");
        }

        _step = "покласти пачку набоїв у рюкзак";
        int left = amount - backpack.GetAllItems().Where(i => i.StringTemplateId == ammoTpl && i is Ammo && !(i.Parent?.Container?.ParentItem is Magazine))
            .Sum(i => i.StackObjectsCount);
        while (left > 0)
        {
            var stack = LooseAmmo(ic, ammoTpl, backpack).OrderByDescending(a => a.StackObjectsCount).FirstOrDefault()
                        ?? throw new AutoKitException("не вистачає набоїв для пачки.");
            int moved = Math.Min(left, stack.StackObjectsCount);
            if (stack.StackObjectsCount > left)
            {
                var address = backpack.Grids.FindLocationForItem(stack)
                              ?? throw new AutoKitException("немає місця в рюкзаку.");
                await Exec(ic, ItemManipulator.SplitExact(stack, left, address, ic, ic, true));
            }
            else
            {
                var op = ItemManipulator.QuickFindAppropriatePlace(stack, ic, new[] { backpack }, ItemManipulator.EMoveItemOrder.PrioritizeTargetsOrder, true);
                if (op.Failed)
                {
                    throw new AutoKitException("немає місця в рюкзаку.");
                }

                await Exec(ic, op);
            }

            left -= moved;
        }
    }

    // ---------------------------------------------------------------- helpers

    private static async Task Exec(InventoryController ic, OperationResult op)
    {
        if (op.Failed)
        {
            throw new AutoKitException(op.Error?.ToString() ?? "операція неможлива.");
        }

        var result = await ic.TryRunNetworkTransaction(op);
        if (!result.Succeed)
        {
            throw new AutoKitException($"сервер відмовив: {result.Error}");
        }
    }

    private static Item Find(InventoryController ic, string id)
    {
        return ic.TryFindItem(id, out var item) && item != null
            ? item
            : throw new AutoKitException($"предмет {id} не знайдено.");
    }

    private static IEnumerable<Item> OwnedItems(InventoryController ic)
    {
        var inventory = ic.Inventory;
        var all = inventory.Stash != null ? inventory.Stash.GetAllItems() : Enumerable.Empty<Item>();
        return all.Concat(inventory.Equipment.GetAllItems())
            .Where(i => i != inventory.Stash && i != inventory.Equipment);
    }

    /// <summary>Loose stacks of one ammo template: not in magazines, chambers or weapons.</summary>
    private static IEnumerable<Ammo> LooseAmmo(InventoryController ic, string ammoTpl, CompoundItem? exclude)
    {
        return OwnedItems(ic)
            .OfType<Ammo>()
            .Where(a => a.StringTemplateId == ammoTpl
                        && a.CurrentAddress is GridItemAddress
                        && a.PinLockState != EItemPinLockState.Locked
                        && !a.GetAllParentItems().Any(p => p is Weapon)
                        && (exclude == null || !IsInside(a, exclude)));
    }

    private static bool IsInside(Item item, Item container)
    {
        return item.GetAllParentItems().Any(p => p == container);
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

    private static void Log(string message)
    {
        if (AutoKitPlugin.Debug.Value)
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
