using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Services.Ragfair;

namespace AutoKit;

/// <summary>
/// Decides what the kit is made of. Never changes the profile: the client performs every
/// purchase, move and repair through the game's own operations so its inventory stays in sync.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class KitPlanner(
    ISptLogger<KitPlanner> logger,
    ProfileHelper profileHelper,
    TemplateTable templateTable,
    TradersTable tradersTable,
    GlobalTable globalTable,
    TraderAssortHelper traderAssortHelper,
    TraderHelper traderHelper,
    RagfairOfferService ragfairOfferService,
    HandbookHelper handbookHelper,
    ItemHelper itemHelper,
    LocaleService localeService,
    RepairConfig repairConfig)
{
    internal static readonly MongoId[] Currencies = [Money.ROUBLES, Money.DOLLARS, Money.EUROS];

    internal ISptLogger<KitPlanner> Logger => logger;
    internal ProfileHelper Profiles => profileHelper;
    internal Dictionary<MongoId, TemplateItem> Templates => templateTable.Items;
    internal TradersTable Traders => tradersTable;
    internal GlobalTable Globals => globalTable;
    internal TraderAssortHelper Assorts => traderAssortHelper;
    internal TraderHelper TraderHelper => traderHelper;
    internal RagfairOfferService Ragfair => ragfairOfferService;
    internal HandbookHelper Handbook => handbookHelper;
    internal ItemHelper Items => itemHelper;
    internal RepairConfig RepairConfig => repairConfig;

    private Dictionary<string, string>? _locale;
    private string? _localeName;

    public PlanResponse Build(MongoId sessionId, bool allowPurchase, string? pinnedWeaponId = null)
    {
        var response = new PlanResponse();
        var pmc = profileHelper.GetPmcProfile(sessionId);
        if (pmc?.Inventory?.Items == null || pmc.Inventory.Stash == null || pmc.Inventory.Equipment == null)
        {
            response.Errors.Add("Профіль персонажа не знайдено.");
            return response;
        }

        try
        {
            new PlanRun(this, AutoKitMod.Config, pmc, sessionId, allowPurchase, response).Execute(pinnedWeaponId);
        }
        catch (PlanException ex)
        {
            response.Errors.Add(ex.Message);
        }

        response.Ok = response.Errors.Count == 0;
        if (AutoKitMod.Config.Debug)
        {
            logger.Info($"[AutoKit] Plan ({(allowPurchase ? "buy" : "final")}): ok={response.Ok}; " +
                        string.Join(" | ", response.Summary.Concat(response.Errors)));
        }

        return response;
    }

    internal string Name(MongoId tpl)
    {
        var lang = AutoKitMod.Config.Locale;
        if (_locale == null || _localeName != lang)
        {
            try
            {
                _locale = localeService.GetLocaleDb(lang);
                _localeName = lang;
            }
            catch
            {
                _locale = new Dictionary<string, string>();
            }
        }

        if (_locale.TryGetValue($"{tpl} ShortName", out var shortName) && !string.IsNullOrWhiteSpace(shortName))
        {
            return shortName;
        }

        return _locale.TryGetValue($"{tpl} Name", out var name) && !string.IsNullOrWhiteSpace(name)
            ? name
            : tpl.ToString();
    }

    internal string TraderName(MongoId traderId)
    {
        var name = Name(traderId);
        if (name != traderId.ToString())
        {
            return name;
        }

        if (_locale != null && _locale.TryGetValue($"{traderId} Nickname", out var nick))
        {
            return nick;
        }

        return tradersTable.TryGetValue(traderId, out var trader) ? trader.Base.Nickname ?? name : name;
    }
}

public sealed class PlanException(string message) : Exception(message);
