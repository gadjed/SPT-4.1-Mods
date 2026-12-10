using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;

namespace AutoKit.Client;

/// <summary>Mirror of the server's PlanResponse (matched by property name).</summary>
internal sealed class PlanDto
{
    public bool Ok { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Summary { get; set; } = new();
    public string? WeaponId { get; set; }
    public bool WeaponEquipped { get; set; }
    public string? ArmorId { get; set; }
    public string? RigId { get; set; }
    public string? BackpackId { get; set; }
    public List<string> MagazineIds { get; set; } = new();
    public string? AmmoTpl { get; set; }
    public int AmmoPack { get; set; }
    public List<string> GrenadeIds { get; set; } = new();
    public List<string> MedIds { get; set; } = new();
    public List<string> Unequip { get; set; } = new();
    public List<PurchaseDto> Purchases { get; set; } = new();
    public List<RepairDto> Repairs { get; set; } = new();
    public Dictionary<string, long> Cost { get; set; } = new();
}

internal sealed class PurchaseDto
{
    public string Source { get; set; } = "";
    public string TraderId { get; set; } = "";
    public string OfferId { get; set; } = "";
    public string Tpl { get; set; } = "";
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public string Currency { get; set; } = "";
    public long Total { get; set; }
}

internal sealed class RepairDto
{
    public string ItemId { get; set; } = "";
    public string Name { get; set; } = "";
    public string TraderId { get; set; } = "";
    public string TraderName { get; set; } = "";
    public double Amount { get; set; }
    public long CostRub { get; set; }
}

/// <summary>
/// The flea purchase request only sends the offer id; this stands in for the offer the
/// flea screen would normally hold.
/// </summary>
internal sealed class OfferReference : IExchangeable
{
    public OfferReference(string id, int count)
    {
        Id = id;
        CurrentItemCount = count;
    }

    public IExchangeRequirement[] Requirements => Array.Empty<IExchangeRequirement>();
    public Item Item => null!;
    public EMemberCategory MemberType => EMemberCategory.Default;
    public int CurrentItemCount { get; }
    public bool OnlyMoney => true;
    public string Id { get; }
    public bool SellInOnePiece => false;
    public DateTime EndTime => DateTime.MaxValue;
    public int BuyRestrictionMax => 0;
    public int BuyRestrictionCurrent { get; set; }
}

internal sealed class AutoKitException(string message) : Exception(message);
