using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace AutoKit;

/// <summary>One way to buy an item: a trader assort entry or a flea offer, paid in one currency.</summary>
internal sealed class Offer
{
    public required string Source { get; init; }
    public required MongoId TraderId { get; init; }
    public required string OfferId { get; init; }
    public required MongoId Tpl { get; init; }
    /// <summary>Root item first, then its attached parts (plates, inserts, mods).</summary>
    public required List<Item> Parts { get; init; }
    public required MongoId Currency { get; init; }
    public required double UnitPrice { get; init; }
    public required double UnitRub { get; init; }
    public required int Stock { get; init; }
    /// <summary>Flea offers sold as one lot must be bought whole.</summary>
    public required bool WholeOnly { get; init; }
}

/// <summary>Trader and flea offers visible to one player, plus the money that player can spend.</summary>
internal sealed class Market
{
    private readonly KitPlanner _planner;
    private readonly ModConfig _config;
    private readonly MongoId _sessionId;
    private readonly bool _fleaUnlocked;
    private readonly Dictionary<MongoId, List<Offer>> _traderOffers = new();
    private readonly Dictionary<MongoId, List<Offer>> _fleaCache = new();
    private readonly Dictionary<string, int> _used = new();

    public Dictionary<MongoId, double> Budget { get; } = new();

    public Market(KitPlanner planner, ModConfig config, PmcData pmc, MongoId sessionId, Dictionary<MongoId, double> balances)
    {
        _planner = planner;
        _config = config;
        _sessionId = sessionId;
        foreach (var (currency, amount) in balances)
        {
            Budget[currency] = amount;
        }

        _fleaUnlocked = config.UseFlea
            && (pmc.Info?.Level ?? 0) >= planner.Globals.Configuration.RagFair.MinUserLevel;

        LoadTraderOffers(pmc);
    }

    public bool FleaUnlocked => _fleaUnlocked;

    public static bool IsTraderUsable(PmcData pmc, MongoId traderId, ModConfig config)
    {
        if (traderId == Traders.FENCE || config.ExcludedTraders.Contains(traderId.ToString()))
        {
            return false;
        }

        return pmc.TradersInfo != null
            && pmc.TradersInfo.TryGetValue(traderId, out var info)
            && info.Unlocked == true;
    }

    private void LoadTraderOffers(PmcData pmc)
    {
        foreach (var traderId in _planner.Traders.Keys.ToList())
        {
            if (!IsTraderUsable(pmc, traderId, _config))
            {
                continue;
            }

            TraderAssort? assort;
            try
            {
                assort = _planner.Assorts.GetAssort(_sessionId, traderId);
            }
            catch (Exception ex)
            {
                _planner.Logger.Warning($"[AutoKit] Assort of {traderId} unavailable: {ex.Message}");
                continue;
            }

            if (assort?.Items == null || assort.BarterScheme == null)
            {
                continue;
            }

            var children = assort.Items
                .Where(i => i.ParentId != null)
                .ToLookup(i => i.ParentId!);

            foreach (var root in assort.Items.Where(i => i.ParentId == "hideout"))
            {
                if (!assort.BarterScheme.TryGetValue(root.Id, out var schemes) || schemes.Count == 0)
                {
                    continue;
                }

                var scheme = schemes[0];
                if (scheme.Count != 1)
                {
                    continue;
                }

                var payment = scheme[0];
                if (!KitPlanner.Currencies.Contains(payment.Template) || payment.SptQuestLocked == true
                    || payment.Count is not > 0)
                {
                    continue;
                }

                int stock = root.Upd?.UnlimitedCount == true
                    ? 100000
                    : (int)(root.Upd?.StackObjectsCount ?? 0);
                if (root.Upd?.BuyRestrictionMax is > 0)
                {
                    stock = Math.Min(stock, root.Upd.BuyRestrictionMax.Value - (root.Upd.BuyRestrictionCurrent ?? 0));
                }

                if (stock <= 0)
                {
                    continue;
                }

                var parts = new List<Item> { root };
                AddDescendants(root, children, parts);
                Add(_traderOffers, new Offer
                {
                    Source = "trader",
                    TraderId = traderId,
                    OfferId = root.Id.ToString(),
                    Tpl = root.Template,
                    Parts = parts,
                    Currency = payment.Template,
                    UnitPrice = payment.Count.Value,
                    UnitRub = _planner.Handbook.InRoubles(payment.Count.Value, payment.Template),
                    Stock = stock,
                    WholeOnly = false,
                });
            }
        }
    }

    private static void AddDescendants(Item parent, ILookup<string, Item> children, List<Item> into)
    {
        foreach (var child in children[parent.Id.ToString()])
        {
            into.Add(child);
            AddDescendants(child, children, into);
        }
    }

    private static void Add(Dictionary<MongoId, List<Offer>> map, Offer offer)
    {
        if (!map.TryGetValue(offer.Tpl, out var list))
        {
            map[offer.Tpl] = list = new List<Offer>();
        }

        list.Add(offer);
    }

    /// <summary>Every offer for a template that still has stock left, cheapest first.</summary>
    public List<Offer> OffersFor(MongoId tpl)
    {
        var result = new List<Offer>();
        if (_traderOffers.TryGetValue(tpl, out var traderOffers))
        {
            result.AddRange(traderOffers);
        }

        result.AddRange(FleaOffers(tpl));
        return result.Where(o => Remaining(o) > 0).OrderBy(o => o.UnitRub).ToList();
    }

    private List<Offer> FleaOffers(MongoId tpl)
    {
        if (!_fleaUnlocked)
        {
            return new List<Offer>();
        }

        if (_fleaCache.TryGetValue(tpl, out var cached))
        {
            return cached;
        }

        var list = new List<Offer>();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var offer in _planner.Ragfair.GetOffersOfType(tpl) ?? Enumerable.Empty<SPTarkov.Server.Core.Models.Eft.Ragfair.RagfairOffer>())
        {
            if (offer.CreatedBy == OfferCreator.Trader || offer.User?.MemberType == MemberCategory.Trader
                || offer.User?.Id == _sessionId || offer.Locked == true)
            {
                continue;
            }

            if (offer.EndTime is { } end && end < now)
            {
                continue;
            }

            var requirements = offer.Requirements?.ToList();
            if (requirements == null || requirements.Count != 1)
            {
                continue;
            }

            var requirement = requirements[0];
            if (!KitPlanner.Currencies.Contains(requirement.TemplateId) || requirement.Count is not > 0)
            {
                continue;
            }

            if (offer.Items == null || offer.Items.Count == 0)
            {
                continue;
            }

            var root = offer.Items.FirstOrDefault(i => i.Id == offer.Root) ?? offer.Items[0];
            if (root.Template != tpl)
            {
                continue;
            }

            int stock = offer.Quantity > 0 ? offer.Quantity : (int)(root.Upd?.StackObjectsCount ?? 1);
            if (stock <= 0)
            {
                continue;
            }

            list.Add(new Offer
            {
                Source = "flea",
                TraderId = offer.User?.Id ?? default,
                OfferId = offer.Id.ToString(),
                Tpl = tpl,
                Parts = offer.Items.ToList(),
                Currency = requirement.TemplateId,
                UnitPrice = requirement.Count.Value,
                UnitRub = _planner.Handbook.InRoubles(requirement.Count.Value, requirement.TemplateId),
                Stock = stock,
                WholeOnly = offer.SellInOnePiece == true,
            });
        }

        _fleaCache[tpl] = list;
        return list;
    }

    public int Remaining(Offer offer)
    {
        _used.TryGetValue(offer.OfferId, out var used);
        return offer.Stock - used;
    }

    public bool CanAfford(Offer offer, int count)
    {
        return Remaining(offer) >= count
            && (!offer.WholeOnly || count == offer.Stock)
            && Budget.GetValueOrDefault(offer.Currency) >= offer.UnitPrice * count;
    }

    /// <summary>Cheapest mix of offers giving <paramref name="count"/> of one template, or null.</summary>
    public List<(Offer Offer, int Count)>? Quote(MongoId tpl, int count)
    {
        var budget = new Dictionary<MongoId, double>(Budget);
        var picks = new List<(Offer, int)>();
        int left = count;
        foreach (var offer in OffersFor(tpl))
        {
            if (left <= 0)
            {
                break;
            }

            int take = Math.Min(left, Remaining(offer));
            int affordable = (int)Math.Floor(budget.GetValueOrDefault(offer.Currency) / offer.UnitPrice);
            take = Math.Min(take, affordable);
            if (offer.WholeOnly && take != offer.Stock)
            {
                continue;
            }

            if (take <= 0)
            {
                continue;
            }

            budget[offer.Currency] = budget.GetValueOrDefault(offer.Currency) - take * offer.UnitPrice;
            picks.Add((offer, take));
            left -= take;
        }

        return left <= 0 ? picks : null;
    }

    public void Commit(Offer offer, int count, PlanResponse response)
    {
        _used[offer.OfferId] = _used.GetValueOrDefault(offer.OfferId) + count;
        long total = (long)Math.Ceiling(offer.UnitPrice * count);
        Budget[offer.Currency] = Budget.GetValueOrDefault(offer.Currency) - total;
        var currency = offer.Currency.ToString();
        response.Cost[currency] = response.Cost.GetValueOrDefault(currency) + total;

        var where = offer.Source == "trader" ? _planner.TraderName(offer.TraderId) : "барахолка";
        response.Purchases.Add(new PurchaseDto
        {
            Source = offer.Source,
            TraderId = offer.TraderId.ToString(),
            OfferId = offer.OfferId,
            Tpl = offer.Tpl.ToString(),
            Name = _planner.Name(offer.Tpl),
            Count = count,
            Currency = currency,
            Total = total,
        });
        response.Summary.Add($"Купити: {_planner.Name(offer.Tpl)} ×{count} — {total:N0} {CurrencySign(offer.Currency)} ({where})");
    }

    public bool SpendRoubles(double amount)
    {
        if (Budget.GetValueOrDefault(Money.ROUBLES) < amount)
        {
            return false;
        }

        Budget[Money.ROUBLES] = Budget.GetValueOrDefault(Money.ROUBLES) - amount;
        return true;
    }

    public static string CurrencySign(MongoId currency)
    {
        if (currency == Money.DOLLARS)
        {
            return "$";
        }

        return currency == Money.EUROS ? "€" : "₽";
    }
}
