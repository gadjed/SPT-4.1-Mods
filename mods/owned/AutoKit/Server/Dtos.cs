using System.Text.Json.Serialization;
using SPTarkov.Server.Core.Models.Utils;

namespace AutoKit;

public record PlanRequest : IRequestData
{
    /// <summary>"buy": may plan purchases. "final": everything must already be owned.</summary>
    [JsonPropertyName("phase")]
    public string? Phase { get; set; }

    /// <summary>"final" only: keep the weapon the "buy" pass chose.</summary>
    [JsonPropertyName("weaponId")]
    public string? WeaponId { get; set; }
}

/// <summary>Shared with the client by property name (PascalCase on both sides).</summary>
public sealed class PlanResponse
{
    public bool Ok { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Summary { get; set; } = new();

    public string? WeaponId { get; set; }
    public bool WeaponEquipped { get; set; }

    public string? ArmorId { get; set; }
    public string? RigId { get; set; }
    public string? BackpackId { get; set; }

    /// <summary>The weapon's own magazine first (if any), then the spares.</summary>
    public List<string> MagazineIds { get; set; } = new();

    public string? AmmoTpl { get; set; }
    public int AmmoPack { get; set; }

    public List<string> GrenadeIds { get; set; } = new();
    public List<string> MedIds { get; set; } = new();

    /// <summary>Equipped items to move back to the stash before dressing.</summary>
    public List<string> Unequip { get; set; } = new();

    public List<PurchaseDto> Purchases { get; set; } = new();
    public List<RepairDto> Repairs { get; set; } = new();

    /// <summary>Currency template id -> amount the plan spends.</summary>
    public Dictionary<string, long> Cost { get; set; } = new();
}

public sealed class PurchaseDto
{
    /// <summary>"trader" or "flea".</summary>
    public string Source { get; set; } = "";
    public string TraderId { get; set; } = "";
    public string OfferId { get; set; } = "";
    public string Tpl { get; set; } = "";
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public string Currency { get; set; } = "";
    public long Total { get; set; }
}

public sealed class RepairDto
{
    public string ItemId { get; set; } = "";
    public string Name { get; set; } = "";
    public string TraderId { get; set; } = "";
    public string TraderName { get; set; } = "";
    public double Amount { get; set; }
    public long CostRub { get; set; }
}
