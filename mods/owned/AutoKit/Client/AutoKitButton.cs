using System;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;

namespace AutoKit.Client;

/// <summary>
/// Clones a vanilla <see cref="DefaultUIButton"/> into the equipment tab. It sits next to
/// Insurance Control's "insure all" button when that exists, otherwise above the vest slot.
/// </summary>
internal static class AutoKitButton
{
    private const string ButtonName = "AutoKitButton";
    private const string InsureAllName = "InsuranceControlInsureAllButton";

    private static DefaultUIButton? _button;
    private static InventoryController? _inventoryController;

    public static SlotView? VestSlot { get; set; }

    public static void Show(EquipmentTab equipmentTab, InventoryController inventoryController)
    {
        _inventoryController = inventoryController;
        if (!AutoKitPlugin.Enabled.Value)
        {
            Hide();
            return;
        }

        EnsureButton(equipmentTab);
        if (_button == null)
        {
            return;
        }

        _button.SetHeaderText(AutoKitPlugin.ButtonLabel.Value, AutoKitPlugin.FontSize.Value);
        _button.Interactable = !AutoKitService.IsBusy;
        _button.gameObject.SetActive(true);
        Layout();
    }

    public static void Hide()
    {
        if (_button != null)
        {
            _button.gameObject.SetActive(false);
        }
    }

    public static void SetInteractable(bool value)
    {
        if (_button != null)
        {
            _button.Interactable = value;
        }
    }

    /// <summary>Called every frame by <see cref="ButtonFollower"/>: the neighbours move as panels rebuild.</summary>
    internal static void Layout()
    {
        if (_button == null || !_button.gameObject.activeSelf)
        {
            return;
        }

        var rt = _button.RectTransform;
        float width = AutoKitPlugin.ButtonWidth.Value;
        float height = AutoKitPlugin.ButtonHeight.Value;
        float gap = AutoKitPlugin.Gap.Value;
        rt.localScale = Vector3.one;
        rt.sizeDelta = new Vector2(width, height);

        var insureAll = FindInsureAll();
        if (insureAll != null)
        {
            var other = (RectTransform)insureAll.transform;
            if (rt.parent != other.parent)
            {
                rt.SetParent(other.parent, false);
            }

            rt.anchorMin = other.anchorMin;
            rt.anchorMax = other.anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            var otherSize = other.rect.size;
            Vector2 offset = AutoKitPlugin.Placement.Value switch
            {
                ButtonPlacement.BelowInsureAll => new Vector2(0f, -(otherSize.y + height) * 0.5f - gap),
                ButtonPlacement.LeftOfInsureAll => new Vector2(-(otherSize.x + width) * 0.5f - gap, 0f),
                _ => new Vector2((otherSize.x + width) * 0.5f + gap, 0f),
            };
            rt.anchoredPosition = other.anchoredPosition + offset;
            rt.SetAsLastSibling();
            return;
        }

        var vest = VestSlot;
        if (vest != null && vest.RectTransform != null && vest.RectTransform.parent is RectTransform parent)
        {
            var slotRt = vest.RectTransform;
            if (rt.parent != parent)
            {
                rt.SetParent(parent, false);
            }

            rt.anchorMin = slotRt.anchorMin;
            rt.anchorMax = slotRt.anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = slotRt.anchoredPosition + new Vector2(0f, slotRt.rect.height * 0.5f + height * 0.5f + gap);
            rt.SetAsLastSibling();
        }
    }

    private static GameObject? _insureAll;
    private static float _nextInsureAllSearch;

    /// <summary>Cached; a missing button is searched for again at most twice a second.</summary>
    private static GameObject? FindInsureAll()
    {
        if (_button == null)
        {
            return null;
        }

        if (_insureAll != null && _insureAll.activeInHierarchy)
        {
            return _insureAll;
        }

        if (Time.unscaledTime < _nextInsureAllSearch)
        {
            return null;
        }

        _nextInsureAllSearch = Time.unscaledTime + 0.5f;
        _insureAll = null;
        foreach (var candidate in _button.transform.root.GetComponentsInChildren<DefaultUIButton>(false))
        {
            if (candidate.name == InsureAllName && candidate.gameObject.activeInHierarchy)
            {
                _insureAll = candidate.gameObject;
                break;
            }
        }

        return _insureAll;
    }

    private static void EnsureButton(EquipmentTab equipmentTab)
    {
        if (_button != null)
        {
            return;
        }

        var template = FindTemplate(equipmentTab);
        if (template == null)
        {
            AutoKitPlugin.Log.LogError("[AutoKit] Could not find a DefaultUIButton template.");
            return;
        }

        var clone = UnityEngine.Object.Instantiate(template, equipmentTab.transform, false);
        clone.name = ButtonName;
        var layout = clone.GetComponent<UnityEngine.UI.LayoutElement>();
        if (layout != null)
        {
            layout.ignoreLayout = true;
        }

        clone.OnClick.RemoveAllListeners();
        clone.OnClick.AddListener(OnClicked);
        clone.gameObject.AddComponent<ButtonFollower>();
        _button = clone;
    }

    private static DefaultUIButton? FindTemplate(EquipmentTab equipmentTab)
    {
        try
        {
            var screen = Singleton<CommonUI>.Instance?.InventoryScreen;
            if (screen != null)
            {
                var back = Traverse.Create(screen).Field("_backButton").GetValue<DefaultUIButton>();
                if (back != null)
                {
                    return back;
                }
            }
        }
        catch (Exception ex)
        {
            AutoKitPlugin.Log.LogDebug($"[AutoKit] Back button lookup failed: {ex.Message}");
        }

        var parents = equipmentTab.GetComponentsInParent<DefaultUIButton>(true);
        return parents is { Length: > 0 } ? parents[0] : UnityEngine.Object.FindObjectOfType<DefaultUIButton>();
    }

    private static void OnClicked()
    {
        if (AutoKitService.IsBusy || _inventoryController == null)
        {
            return;
        }

        _ = AutoKitService.Run(_inventoryController);
    }

    private sealed class ButtonFollower : MonoBehaviour
    {
        private void LateUpdate()
        {
            Layout();
        }
    }
}
