using System;
using System.Collections.Generic;
using System.Linq;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Insurance;

namespace InsuranceControl.Client;

/// <summary>
/// Collects equippable player gear and insures it via vanilla <see cref="InsuranceCompany"/>.
/// No confirmation dialog — same purchase path as context-menu insure.
/// </summary>
internal static class InsureAllService
{
    private static bool _busy;

    public static bool IsBusy => _busy;

    public static void InsureEquippedGear(
        InventoryController inventoryController,
        InsuranceCompany insurance,
        Action? onFinished = null)
    {
        if (_busy)
        {
            return;
        }

        if (inventoryController?.Inventory == null || insurance == null)
        {
            Notify("Застраховать все: инвентарь недоступен.", true);
            onFinished?.Invoke();
            return;
        }

        var insurerId = InsuranceControlPlugin.GetSelectedInsurerId();
        var insurerName = InsuranceControlPlugin.GetSelectedInsurerDisplayName();
        var insurer = insurance.Insurers?.FirstOrDefault(t =>
            string.Equals(t.Id, insurerId, StringComparison.OrdinalIgnoreCase));
        if (insurer == null)
        {
            Notify($"Застраховать все: {insurerName} недоступен как страховщик.", true);
            onFinished?.Invoke();
            return;
        }

        var rootItems = CollectEquipmentItems(inventoryController.Inventory);
        if (rootItems.Count == 0)
        {
            Notify("Застраховать все: нечего страховать на персонаже.", false);
            onFinished?.Invoke();
            return;
        }

        var insuranceItems = rootItems.Select(InsuredItem.FindOrCreate).ToList();
        var insurable = BuildInsurableList(insurance, insuranceItems);

        if (insurable.Count == 0)
        {
            Notify("Застраховать все: всё уже застраховано.", false);
            onFinished?.Invoke();
            return;
        }

        _busy = true;
        if (InsuranceControlPlugin.Debug.Value)
        {
            InsuranceControlPlugin.Log.LogInfo(
                $"[InsuranceControl] Pricing {insurable.Count} item(s) with {insurerName} ({insurer.Id}).");
        }

        try
        {
            insurance.GetInsurePriceAsync(insurable, _ =>
            {
                try
                {
                    int price = SumPrice(insurance, insurer.Id, insurable);
                    int rubles = GetPlayerRubles(inventoryController.Inventory);
                    if (price > rubles)
                    {
                        Notify($"Застраховать все: недостаточно денег (нужно {price:N0} ₽).", true);
                        Finish(onFinished);
                        return;
                    }

                    insurance.SelectedInsurerId = insurer.Id;
                    insurance.InsureItems(insurable, result =>
                    {
                        try
                        {
                            if (result.Failed)
                            {
                                Notify($"Страховка не удалась: {result.Error}", true);
                                InsuranceControlPlugin.Log.LogWarning(
                                    $"[InsuranceControl] InsureItems failed: {result.Error}");
                            }
                            else
                            {
                                Notify(
                                    $"Застраховано у {insurerName}: {insurable.Count} шт. ({price:N0} ₽).",
                                    false);
                                if (InsuranceControlPlugin.Debug.Value)
                                {
                                    InsuranceControlPlugin.Log.LogInfo(
                                        $"[InsuranceControl] Insured {insurable.Count} item(s) for {price} RUB via {insurerName}.");
                                }
                            }
                        }
                        finally
                        {
                            Finish(onFinished);
                        }
                    });
                }
                catch (Exception ex)
                {
                    InsuranceControlPlugin.Log.LogError($"[InsuranceControl] Price callback error: {ex}");
                    Notify("Страховка не удалась (см. лог BepInEx).", true);
                    Finish(onFinished);
                }
            });
        }
        catch (Exception ex)
        {
            InsuranceControlPlugin.Log.LogError($"[InsuranceControl] GetInsurePriceAsync error: {ex}");
            Notify("Страховка не удалась (см. лог BepInEx).", true);
            Finish(onFinished);
        }
    }

    private static void Finish(Action? onFinished)
    {
        _busy = false;
        onFinished?.Invoke();
    }

    private static List<Item> CollectEquipmentItems(Inventory inventory)
    {
        return inventory.GetPlayerItems(EPlayerItems.Equipment)
            .Where(i => i != null)
            .ToList();
    }

    private static List<InsuredItem> BuildInsurableList(
        InsuranceCompany insurance,
        List<InsuredItem> roots)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<InsuredItem>();

        void TryAdd(InsuredItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id) || !seen.Add(item.Id))
            {
                return;
            }

            if (!insurance.ItemTypeAvailableForInsurance(item) || insurance.InsuredItems.Contains(item))
            {
                return;
            }

            result.Add(item);
        }

        foreach (var root in roots)
        {
            TryAdd(root);
            foreach (var child in insurance.GetFlattenChildren(root))
            {
                TryAdd(child);
            }
        }

        return result;
    }

    private static int SumPrice(InsuranceCompany insurance, string insurerId, List<InsuredItem> items)
    {
        int total = 0;
        foreach (var item in items)
        {
            var summary = insurance.InsureSummary.GetInsurePrice(item, insurerId);
            if (summary != null && summary.Loaded)
            {
                total += summary.Amount;
            }
        }

        return total;
    }

    private static int GetPlayerRubles(Inventory inventory)
    {
        var stash = inventory?.Stash;
        if (stash?.Grid == null)
        {
            return 0;
        }

        var sums = InventoryExtension.GetMoneySums(stash.Grid.ContainedItems.Keys);
        return sums.TryGetValue(ECurrencyType.RUB, out int rub) ? rub : 0;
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
