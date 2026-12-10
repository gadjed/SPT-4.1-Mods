using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace AutoKit;

/// <summary>One planning pass for one player.</summary>
internal sealed class PlanRun
{
    private static readonly MongoId[] NonPrimaryWeapons =
    [
        BaseClasses.PISTOL, BaseClasses.REVOLVER, BaseClasses.KNIFE, BaseClasses.THROW_WEAP,
        BaseClasses.GRENADE_LAUNCHER, BaseClasses.ROCKET_LAUNCHER, BaseClasses.SPECIAL_WEAPON,
    ];

    private readonly KitPlanner _p;
    private readonly ModConfig _cfg;
    private readonly PmcData _pmc;
    private readonly bool _allowPurchase;
    private readonly PlanResponse _r;
    private readonly Market _market;

    private readonly Dictionary<string, Item> _byId;
    private readonly ILookup<string, Item> _children;
    private readonly string _stashId;
    private readonly string _equipmentId;
    private readonly HashSet<string> _claimed = new();
    private readonly List<Item> _owned;

    public PlanRun(KitPlanner planner, ModConfig config, PmcData pmc, MongoId sessionId, bool allowPurchase, PlanResponse response)
    {
        _p = planner;
        _cfg = config;
        _pmc = pmc;
        _allowPurchase = allowPurchase;
        _r = response;

        var items = pmc.Inventory!.Items!;
        _byId = new Dictionary<string, Item>();
        foreach (var item in items)
        {
            _byId[item.Id.ToString()] = item;
        }

        _children = items.Where(i => i.ParentId != null).ToLookup(i => i.ParentId!);
        _stashId = pmc.Inventory.Stash!.Value.ToString();
        _equipmentId = pmc.Inventory.Equipment!.Value.ToString();
        _owned = items.Where(i => Id(i) != _stashId && Id(i) != _equipmentId && Available(i)).ToList();

        var balances = new Dictionary<MongoId, double>();
        foreach (var item in items.Where(i => KitPlanner.Currencies.Contains(i.Template) && Available(i)))
        {
            balances[item.Template] = balances.GetValueOrDefault(item.Template) + (item.Upd?.StackObjectsCount ?? 1);
        }

        _market = new Market(planner, config, pmc, sessionId, balances);
    }

    public void Execute(string? pinnedWeaponId)
    {
        var weapon = PickWeapon(pinnedWeaponId);
        _r.WeaponId = Id(weapon);
        _claimed.Add(Id(weapon));
        Repair([weapon]);

        var weaponTpl = T(weapon.Template)!;
        var magFilter = MagazineFilter(weaponTpl);
        var mags = PickMagazines(weapon, magFilter);
        PickAmmo(weaponTpl, mags);

        PickGrenades();
        PickMed("Хірургічний набір", t => HasEffect(t, DamageEffectType.DestroyedPart));
        PickMed("Кровоспинне (сильна кровотеча)", t => HasEffect(t, DamageEffectType.HeavyBleeding)
            && !HasEffect(t, DamageEffectType.DestroyedPart) && !IsBase(t.Id, BaseClasses.MED_KIT));
        PickMed("Бинт", t => HasEffect(t, DamageEffectType.LightBleeding)
            && !HasEffect(t, DamageEffectType.HeavyBleeding) && !HasEffect(t, DamageEffectType.DestroyedPart)
            && !IsBase(t.Id, BaseClasses.MED_KIT));

        PickBackpack();
        PickArmor();

        var helmet = Equipped("Headwear");
        if (helmet != null)
        {
            Repair(WithDescendants(helmet));
        }
    }

    // ---------------------------------------------------------------- weapon

    private Item PickWeapon(string? pinnedWeaponId)
    {
        if (pinnedWeaponId != null && _byId.TryGetValue(pinnedWeaponId, out var pinned)
            && _owned.Contains(pinned) && WeaponProblem(pinned) == null)
        {
            _r.WeaponEquipped = pinned.ParentId == _equipmentId;
            _r.Summary.Add($"Зброя: {_p.Name(pinned.Template)}");
            return pinned;
        }

        foreach (var slot in new[] { "FirstPrimaryWeapon", "SecondPrimaryWeapon" })
        {
            var equipped = Equipped(slot);
            if (equipped == null)
            {
                continue;
            }

            var why = WeaponProblem(equipped);
            if (why != null)
            {
                throw new PlanException($"Зброя в руках ({_p.Name(equipped.Template)}): {why}");
            }

            _r.WeaponEquipped = true;
            _r.Summary.Add($"Зброя: {_p.Name(equipped.Template)} (в руках)");
            return equipped;
        }

        // Nothing in hands: the stash weapon that is missing the least.
        Item? best = null;
        (int Missing, int Ammo) bestScore = (int.MaxValue, 0);
        foreach (var candidate in Owned().Where(i => i.ParentId == _stashId))
        {
            if (WeaponProblem(candidate) != null)
            {
                continue;
            }

            var tpl = T(candidate.Template)!;
            var filter = MagazineFilter(tpl);
            int mags = Owned().Count(i => IsUsableMagazine(i, filter, candidate));
            int ammo = AmmoChoices(tpl).Select(a => LooseAmmo(a.Id)).DefaultIfEmpty(0).Max();
            int missing = Math.Max(0, _cfg.Magazines - mags) + (ammo >= _cfg.Magazines * 30 + _cfg.AmmoPackSize ? 0 : 1);
            if (missing < bestScore.Missing || (missing == bestScore.Missing && ammo > bestScore.Ammo))
            {
                best = candidate;
                bestScore = (missing, ammo);
            }
        }

        if (best == null)
        {
            throw new PlanException("У руках немає зброї, а на складі немає придатної основної зброї зі знімними магазинами.");
        }

        _r.WeaponEquipped = false;
        _r.Summary.Add($"Зброя: {_p.Name(best.Template)} (зі складу)");
        return best;
    }

    private string? WeaponProblem(Item weapon)
    {
        var tpl = T(weapon.Template);
        if (tpl?.Properties == null || !IsBase(weapon.Template, BaseClasses.WEAPON)
            || NonPrimaryWeapons.Any(b => IsBase(weapon.Template, b)))
        {
            return "це не основна зброя";
        }

        if (string.IsNullOrEmpty(tpl.Properties.AmmoCaliber))
        {
            return "невідомий калібр";
        }

        if (tpl.Properties.ReloadMode is not (ReloadMode.ExternalMagazine or ReloadMode.ExternalMagazineWithInternalReloadSupport))
        {
            return "немає знімних магазинів";
        }

        if (MagazineFilter(tpl).Count == 0)
        {
            return "немає слота магазина";
        }

        foreach (var slot in tpl.Properties.Slots ?? Enumerable.Empty<Slot>())
        {
            if (slot.Required == true && !_children[Id(weapon)].Any(c => c.SlotId == slot.Name))
            {
                return $"не зібрана (бракує {slot.Name})";
            }
        }

        return null;
    }

    private static HashSet<MongoId> MagazineFilter(TemplateItem weaponTpl)
    {
        var slot = weaponTpl.Properties?.Slots?.FirstOrDefault(s => s.Name == "mod_magazine");
        return slot?.Properties?.Filters?.FirstOrDefault()?.Filter ?? new HashSet<MongoId>();
    }

    // ---------------------------------------------------------------- magazines and ammo

    private sealed record MagPick(Item? Owned, MongoId Tpl, int Capacity);

    private bool IsMagazineTpl(MongoId tpl)
    {
        return IsBase(tpl, BaseClasses.MAGAZINE) && !IsBase(tpl, BaseClasses.CYLINDER_MAGAZINE);
    }

    private int Capacity(MongoId magTpl)
    {
        return (int)(T(magTpl)?.Properties?.Cartridges?.FirstOrDefault()?.MaxCount ?? 0);
    }

    private bool IsUsableMagazine(Item item, HashSet<MongoId> filter, Item weapon)
    {
        if (!IsMagazineTpl(item.Template) || !Accepts(filter, item.Template) || _claimed.Contains(Id(item)))
        {
            return false;
        }

        // Magazines inside other weapons are not touched; the chosen weapon's own one is fine.
        var parent = Parent(item);
        if (parent != null && IsBase(parent.Template, BaseClasses.WEAPON))
        {
            return parent.Id == weapon.Id && item.SlotId == "mod_magazine";
        }

        return !InsideWeapon(item);
    }

    private List<MagPick> PickMagazines(Item weapon, HashSet<MongoId> filter)
    {
        var picks = new List<MagPick>();
        var attached = _children[Id(weapon)].FirstOrDefault(c => c.SlotId == "mod_magazine");
        if (attached != null && IsUsableMagazine(attached, filter, weapon))
        {
            picks.Add(new MagPick(attached, attached.Template, Capacity(attached.Template)));
        }

        foreach (var mag in Owned()
                     .Where(i => i != attached && IsUsableMagazine(i, filter, weapon))
                     .OrderByDescending(i => Capacity(i.Template)))
        {
            if (picks.Count >= _cfg.Magazines)
            {
                break;
            }

            picks.Add(new MagPick(mag, mag.Template, Capacity(mag.Template)));
        }

        foreach (var pick in picks)
        {
            _claimed.Add(Id(pick.Owned!));
            _r.MagazineIds.Add(Id(pick.Owned!));
        }

        int missing = _cfg.Magazines - picks.Count;
        if (missing > 0)
        {
            RequirePurchase($"Магазини ({missing} шт.)");
            var candidates = _p.Templates.Keys
                .Where(t => Accepts(filter, t) && IsMagazineTpl(t) && Capacity(t) > 0)
                .OrderBy(t => Cells(t) <= _cfg.MaxMagazineCells ? 0 : 1)
                .ThenByDescending(Capacity)
                .ToList();

            foreach (var tpl in candidates)
            {
                if (missing <= 0)
                {
                    break;
                }

                var quote = _market.Quote(tpl, missing) ?? QuotePartial(tpl, missing);
                if (quote == null)
                {
                    continue;
                }

                foreach (var (offer, count) in quote)
                {
                    _market.Commit(offer, count, _r);
                    for (int i = 0; i < count; i++)
                    {
                        picks.Add(new MagPick(null, tpl, Capacity(tpl)));
                    }

                    missing -= count;
                }
            }

            if (missing > 0)
            {
                throw new PlanException($"Не вдалося купити магазини для {_p.Name(weapon.Template)}: немає пропозицій або грошей.");
            }
        }

        _r.Summary.Add($"Магазини: {string.Join(", ", picks.Select(m => _p.Name(m.Tpl)))}");
        return picks;
    }

    /// <summary>Largest affordable part of the wanted count from one template.</summary>
    private List<(Offer, int)>? QuotePartial(MongoId tpl, int wanted)
    {
        for (int n = wanted - 1; n > 0; n--)
        {
            var quote = _market.Quote(tpl, n);
            if (quote != null)
            {
                return quote;
            }
        }

        return null;
    }

    private IEnumerable<TemplateItem> AmmoChoices(TemplateItem weaponTpl)
    {
        var caliber = weaponTpl.Properties!.AmmoCaliber;
        return _p.Templates.Values.Where(t =>
            t.Properties != null
            && t.Properties.Caliber == caliber
            && (t.Properties.PenetrationPower ?? 0) >= _cfg.MinPenetration
            && IsBase(t.Id, BaseClasses.AMMO));
    }

    private void PickAmmo(TemplateItem weaponTpl, List<MagPick> mags)
    {
        int capacity = mags.Sum(m => m.Capacity);
        var choices = AmmoChoices(weaponTpl)
            .Where(a => mags.All(m => Accepts(T(m.Tpl)?.Properties?.Cartridges?.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault()?.Filter, a.Id)))
            .OrderByDescending(a => a.Properties!.PenetrationPower ?? 0)
            .ToList();

        if (choices.Count == 0)
        {
            throw new PlanException($"Немає набоїв калібру {weaponTpl.Properties!.AmmoCaliber} з пробиттям від {_cfg.MinPenetration}, що підходять до магазинів.");
        }

        int Need(TemplateItem ammo) => Math.Max(0, capacity + _cfg.AmmoPackSize - InChosenMagazines(mags, ammo.Id));

        // Ammo already owned in full wins; otherwise the best penetration that can be bought.
        var owned = choices.FirstOrDefault(a => LooseAmmo(a.Id) >= Need(a));
        if (owned != null)
        {
            SetAmmo(owned, Need(owned));
            return;
        }

        RequirePurchase($"Набої {weaponTpl.Properties!.AmmoCaliber}");
        foreach (var ammo in choices)
        {
            int shortfall = Need(ammo) - LooseAmmo(ammo.Id);
            var quote = _market.Quote(ammo.Id, shortfall);
            if (quote == null)
            {
                continue;
            }

            foreach (var (offer, count) in quote)
            {
                _market.Commit(offer, count, _r);
            }

            SetAmmo(ammo, Need(ammo));
            return;
        }

        throw new PlanException($"Не вдалося купити набої калібру {weaponTpl.Properties!.AmmoCaliber} з пробиттям від {_cfg.MinPenetration}: немає пропозицій або грошей.");
    }

    private void SetAmmo(TemplateItem ammo, int needed)
    {
        _r.AmmoTpl = ammo.Id.ToString();
        _r.AmmoPack = _cfg.AmmoPackSize;
        _r.Summary.Add($"Набої: {_p.Name(ammo.Id)} (пробиття {ammo.Properties!.PenetrationPower}), потрібно {needed} шт.");
    }

    private int InChosenMagazines(List<MagPick> mags, MongoId ammoTpl)
    {
        return mags.Where(m => m.Owned != null)
            .SelectMany(m => _children[Id(m.Owned!)])
            .Where(c => c.Template == ammoTpl)
            .Sum(c => (int)(c.Upd?.StackObjectsCount ?? 1));
    }

    /// <summary>Rounds of a template lying loose in the stash or on the character.</summary>
    private int LooseAmmo(MongoId tpl)
    {
        return Owned()
            .Where(i => i.Template == tpl && IsLooseAmmo(i))
            .Sum(i => (int)(i.Upd?.StackObjectsCount ?? 1));
    }

    private bool IsLooseAmmo(Item item)
    {
        var slot = item.SlotId ?? "";
        return !slot.StartsWith("cartridges") && !slot.StartsWith("patron_in_weapon") && !slot.StartsWith("camora")
            && !InsideWeapon(item);
    }

    // ---------------------------------------------------------------- grenades and meds

    private void PickGrenades()
    {
        var owned = Owned()
            .Where(i => IsBase(i.Template, BaseClasses.THROW_WEAP) && !InsideWeapon(i) && !_claimed.Contains(Id(i)))
            .OrderBy(i => RootOf(i) == _equipmentId ? 0 : 1)
            .Take(_cfg.Grenades)
            .ToList();
        foreach (var grenade in owned)
        {
            _claimed.Add(Id(grenade));
            _r.GrenadeIds.Add(Id(grenade));
        }

        int missing = _cfg.Grenades - owned.Count;
        if (missing > 0)
        {
            RequirePurchase($"Гранати ({missing} шт.)");
            var offers = _p.Templates.Keys
                .Where(t => IsBase(t, BaseClasses.THROW_WEAP))
                .SelectMany(t => _market.OffersFor(t))
                .OrderBy(o => o.UnitRub);
            foreach (var offer in offers)
            {
                if (missing <= 0)
                {
                    break;
                }

                int take = Math.Min(missing, _market.Remaining(offer));
                while (take > 0 && !_market.CanAfford(offer, take))
                {
                    take--;
                }

                if (take > 0)
                {
                    _market.Commit(offer, take, _r);
                    missing -= take;
                }
            }

            if (missing > 0)
            {
                throw new PlanException("Не вдалося купити гранати: немає пропозицій або грошей.");
            }
        }

        if (owned.Count > 0)
        {
            _r.Summary.Add($"Гранати зі складу: {string.Join(", ", owned.Select(g => _p.Name(g.Template)))}");
        }
    }

    private void PickMed(string label, Func<TemplateItem, bool> category)
    {
        bool InCategory(MongoId tpl)
        {
            var t = T(tpl);
            return t?.Properties != null && IsBase(tpl, BaseClasses.MEDS) && category(t);
        }

        double Rank(MongoId tpl)
        {
            var props = T(tpl)!.Properties!;
            return (props.MaxHpResource ?? 0) * 1000 - (props.MedUseTime ?? 0);
        }

        var owned = Owned()
            .Where(i => InCategory(i.Template) && !_claimed.Contains(Id(i)) && !InsideWeapon(i)
                        && (i.Upd?.MedKit?.HpResource ?? 1) > 0)
            .OrderByDescending(i => Rank(i.Template))
            .ThenByDescending(i => i.Upd?.MedKit?.HpResource ?? 0)
            .FirstOrDefault();
        if (owned != null)
        {
            _claimed.Add(Id(owned));
            _r.MedIds.Add(Id(owned));
            _r.Summary.Add($"{label}: {_p.Name(owned.Template)} (зі складу)");
            return;
        }

        RequirePurchase(label);
        foreach (var tpl in _p.Templates.Keys.Where(InCategory).OrderByDescending(Rank))
        {
            var offer = _market.OffersFor(tpl).FirstOrDefault(o => _market.CanAfford(o, 1));
            if (offer != null)
            {
                _market.Commit(offer, 1, _r);
                return;
            }
        }

        throw new PlanException($"{label}: немає на складі й не вдалося купити.");
    }

    // ---------------------------------------------------------------- backpack and armor

    private void PickBackpack()
    {
        var equipped = Equipped("Backpack");
        if (equipped != null)
        {
            _r.BackpackId = Id(equipped);
            _r.Summary.Add($"Рюкзак: {_p.Name(equipped.Template)} (вдягнутий)");
            return;
        }

        var empty = Owned()
            .Where(i => i.ParentId == _stashId && IsBase(i.Template, BaseClasses.BACKPACK) && !_children[Id(i)].Any())
            .OrderByDescending(i => Cells(i.Template))
            .FirstOrDefault();
        if (empty != null)
        {
            _r.BackpackId = Id(empty);
            _r.Summary.Add($"Рюкзак: {_p.Name(empty.Template)} (зі складу)");
            return;
        }

        RequirePurchase("Рюкзак");
        var offer = _p.Templates.Keys
            .Where(t => IsBase(t, BaseClasses.BACKPACK))
            .SelectMany(t => _market.OffersFor(t))
            .Where(o => _market.CanAfford(o, 1))
            .OrderBy(o => o.UnitRub)
            .FirstOrDefault()
            ?? throw new PlanException("Рюкзак: порожнього немає, а купити не вдалося.");
        _market.Commit(offer, 1, _r);
    }

    private sealed class ArmorCandidate
    {
        public Item? Owned;
        public Offer? Offer;
        public MongoId Tpl;
        public int Class;
        public double Durability;
        public int Cells;
    }

    private void PickArmor()
    {
        var body = Rank(ArmorCandidates(armored: true, rig: false), armor: true);
        var armoredRig = Rank(ArmorCandidates(armored: true, rig: true), armor: true);

        if (armoredRig != null && (body == null || armoredRig.Class > body.Class))
        {
            UseArmorCandidate(armoredRig, "Бронерозгрузка");
            _r.RigId = armoredRig.Owned != null ? Id(armoredRig.Owned) : null;
            _r.ArmorId = null;
        }
        else if (body != null)
        {
            UseArmorCandidate(body, "Бронежилет");
            _r.ArmorId = body.Owned != null ? Id(body.Owned) : null;

            var rig = Rank(ArmorCandidates(armored: false, rig: true), armor: false)
                      ?? throw new PlanException("Розгрузка: немає на складі й не вдалося купити.");
            UseArmorCandidate(rig, "Розгрузка");
            _r.RigId = rig.Owned != null ? Id(rig.Owned) : null;
        }
        else
        {
            throw new PlanException("Броня: немає на складі й не вдалося купити.");
        }

        var equippedArmor = Equipped("ArmorVest");
        if (equippedArmor != null && Id(equippedArmor) != _r.ArmorId)
        {
            _r.Unequip.Add(Id(equippedArmor));
        }

        var equippedRig = Equipped("TacticalVest");
        if (equippedRig != null && Id(equippedRig) != _r.RigId)
        {
            _r.Unequip.Add(Id(equippedRig));
        }
    }

    private void UseArmorCandidate(ArmorCandidate candidate, string label)
    {
        if (candidate.Owned != null)
        {
            _claimed.Add(Id(candidate.Owned));
            var where = RootOf(candidate.Owned) == _equipmentId ? "вдягнута" : "зі складу";
            var cls = candidate.Class > 0 ? $", клас {candidate.Class}" : "";
            _r.Summary.Add($"{label}: {_p.Name(candidate.Tpl)}{cls} ({where})");
            Repair(WithDescendants(candidate.Owned));
            return;
        }

        RequirePurchase(label);
        _market.Commit(candidate.Offer!, 1, _r);
    }

    private ArmorCandidate? Rank(IEnumerable<ArmorCandidate> candidates, bool armor)
    {
        var usable = candidates.Where(c => c.Owned != null || (_allowPurchase && _market.CanAfford(c.Offer!, 1)));
        var ordered = armor
            ? usable.OrderByDescending(c => c.Class)
                .ThenBy(c => c.Owned != null ? 0 : 1)
                .ThenByDescending(c => c.Durability)
                .ThenBy(c => c.Offer?.UnitRub ?? 0)
            : usable.OrderByDescending(c => c.Cells >= 10 ? 1 : 0)
                .ThenBy(c => c.Owned != null ? 0 : 1)
                .ThenByDescending(c => c.Cells)
                .ThenBy(c => c.Offer?.UnitRub ?? 0);
        return ordered.FirstOrDefault();
    }

    private IEnumerable<ArmorCandidate> ArmorCandidates(bool armored, bool rig)
    {
        var baseClass = rig ? BaseClasses.VEST : BaseClasses.ARMOR;

        bool Fits(MongoId tpl, int cls)
        {
            if (!IsBase(tpl, baseClass))
            {
                return false;
            }

            if (!rig)
            {
                return cls > 0;
            }

            return armored ? cls > 0 : cls == 0 && T(tpl)?.Properties?.BlocksArmorVest != true;
        }

        var owned = new List<Item>();
        foreach (var slot in new[] { "ArmorVest", "TacticalVest" })
        {
            var equipped = Equipped(slot);
            if (equipped != null)
            {
                owned.Add(equipped);
            }
        }

        owned.AddRange(Owned().Where(i => i.ParentId == _stashId));
        foreach (var item in owned.Where(i => !_claimed.Contains(Id(i))))
        {
            var (cls, durability) = ArmorScore(WithDescendants(item));
            if (Fits(item.Template, cls))
            {
                yield return new ArmorCandidate
                {
                    Owned = item, Tpl = item.Template, Class = cls, Durability = durability, Cells = Cells(item.Template),
                };
            }
        }

        if (!_allowPurchase)
        {
            yield break;
        }

        foreach (var tpl in _p.Templates.Keys.Where(t => IsBase(t, baseClass)))
        {
            foreach (var offer in _market.OffersFor(tpl))
            {
                var (cls, durability) = ArmorScore(offer.Parts);
                if (Fits(tpl, cls))
                {
                    yield return new ArmorCandidate
                    {
                        Offer = offer, Tpl = tpl, Class = cls, Durability = durability, Cells = Cells(tpl),
                    };
                }
            }
        }
    }

    private (int Class, double Durability) ArmorScore(IEnumerable<Item> parts)
    {
        int cls = 0;
        double durability = 0;
        foreach (var part in parts)
        {
            var props = T(part.Template)?.Properties;
            int partClass = props?.ArmorClass ?? 0;
            if (partClass <= 0)
            {
                continue;
            }

            cls = Math.Max(cls, partClass);
            durability += part.Upd?.Repairable?.MaxDurability ?? props!.MaxDurability ?? 0;
        }

        return (cls, durability);
    }

    // ---------------------------------------------------------------- repair

    private void Repair(IEnumerable<Item> items)
    {
        foreach (var item in items)
        {
            var repairable = item.Upd?.Repairable;
            if (repairable?.Durability == null || repairable.MaxDurability is not > 0)
            {
                continue;
            }

            double max = repairable.MaxDurability.Value;
            double durability = repairable.Durability.Value;
            if (durability >= max * _cfg.RepairThreshold)
            {
                continue;
            }

            double amount = max - durability;
            var best = RepairOptions(item, amount)
                .OrderBy(o => o.Quality)
                .ThenBy(o => o.Cost)
                .FirstOrDefault();
            if (best.TraderId == default)
            {
                throw new PlanException($"Ремонт: ніхто з торговців не ремонтує {_p.Name(item.Template)}.");
            }

            if (!_market.SpendRoubles(best.Cost))
            {
                throw new PlanException($"Ремонт {_p.Name(item.Template)}: не вистачає грошей ({best.Cost:N0} ₽).");
            }

            var rub = Money.ROUBLES.ToString();
            _r.Cost[rub] = _r.Cost.GetValueOrDefault(rub) + best.Cost;
            var traderName = _p.TraderName(best.TraderId);
            _r.Repairs.Add(new RepairDto
            {
                ItemId = Id(item),
                Name = _p.Name(item.Template),
                TraderId = best.TraderId.ToString(),
                TraderName = traderName,
                Amount = amount,
                CostRub = best.Cost,
            });
            _r.Summary.Add($"Ремонт: {_p.Name(item.Template)} {durability:0}/{max:0} — {best.Cost:N0} ₽ ({traderName})");
        }
    }

    private IEnumerable<(MongoId TraderId, double Quality, long Cost)> RepairOptions(Item item, double amount)
    {
        var props = T(item.Template)?.Properties;
        if (props?.RepairCost == null)
        {
            yield break;
        }

        foreach (var (traderId, trader) in _p.Traders)
        {
            var repair = trader.Base.Repair;
            if (repair?.Availability != true || !Market.IsTraderUsable(_pmc, traderId, _cfg))
            {
                continue;
            }

            if (repair.ExcludedIdList?.Contains(item.Template.ToString()) == true
                || repair.ExcludedCategory?.Any(c => IsBase(item.Template, c)) == true)
            {
                continue;
            }

            double coefficient = _p.TraderHelper.GetLoyaltyLevel(traderId, _pmc).RepairPriceCoefficient ?? 0;
            double multiplier = coefficient <= 0 ? 1.0 : coefficient / 100.0 + 1.0;
            long cost = (long)Math.Round(props.RepairCost.Value * amount * multiplier * _p.RepairConfig.PriceMultiplier);
            yield return (traderId, repair.Quality ?? 1, cost);
        }
    }

    // ---------------------------------------------------------------- helpers

    private void RequirePurchase(string what)
    {
        if (!_allowPurchase)
        {
            throw new PlanException($"{what}: не знайдено на складі після покупки.");
        }
    }

    private TemplateItem? T(MongoId tpl) => _p.Templates.TryGetValue(tpl, out var t) ? t : null;

    private bool IsBase(MongoId tpl, MongoId baseClass) => _p.Items.IsOfBaseclass(tpl, baseClass);

    private bool Accepts(HashSet<MongoId>? filter, MongoId tpl)
    {
        return filter != null && (filter.Contains(tpl) || filter.Any(f => IsBase(tpl, f)));
    }

    private static bool HasEffect(TemplateItem tpl, DamageEffectType effect)
    {
        return tpl.Properties?.EffectsDamage?.ContainsKey(effect) == true;
    }

    private int Cells(MongoId tpl)
    {
        var props = T(tpl)?.Properties;
        if (props == null)
        {
            return 0;
        }

        if (IsMagazineTpl(tpl))
        {
            return (props.Width ?? 1) * (props.Height ?? 1);
        }

        return (props.Grids ?? Enumerable.Empty<Grid>())
            .Sum(g => (g.Properties?.CellsH ?? 0) * (g.Properties?.CellsV ?? 0));
    }

    private static string Id(Item item) => item.Id.ToString();

    private Item? Equipped(string slot) => _children[_equipmentId].FirstOrDefault(i => i.SlotId == slot);

    private Item? Parent(Item item) => item.ParentId != null && _byId.TryGetValue(item.ParentId, out var parent) ? parent : null;

    private string? RootOf(Item item)
    {
        var current = item;
        for (int depth = 0; depth < 64; depth++)
        {
            var parent = Parent(current);
            if (parent == null)
            {
                return Id(current);
            }

            current = parent;
        }

        return null;
    }

    private bool InsideWeapon(Item item)
    {
        for (var parent = Parent(item); parent != null; parent = Parent(parent))
        {
            if (IsBase(parent.Template, BaseClasses.WEAPON))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Items the player can use: in the stash or on the character, not locked.</summary>
    private bool Available(Item item)
    {
        if (item.Upd?.PinLockState == PinLockState.Locked)
        {
            return false;
        }

        var root = RootOf(item);
        return root == _stashId || root == _equipmentId;
    }

    private List<Item> Owned() => _owned;

    private List<Item> WithDescendants(Item root)
    {
        var list = new List<Item> { root };
        for (int i = 0; i < list.Count; i++)
        {
            list.AddRange(_children[Id(list[i])]);
        }

        return list;
    }
}
