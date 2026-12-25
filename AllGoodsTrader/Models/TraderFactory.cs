using System.Reflection;
using AllGoodsTrader.Configs;
using AllGoodsTrader.Services;
using AllGoodsTrader.SptHelpers;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;

namespace AllGoodsTrader.Models;

// 在TraderRegistration范围内尽可能靠后
[Injectable(InjectionType.Singleton, TypePriority =
    OnLoadOrder.TraderRegistration + (OnLoadOrder.Routers - OnLoadOrder.TraderRegistration - 1)
)]
public class TraderFactory(
    TimeUtil timeUtil,
    ModHelper modHelper,
    ItemHelper itemHelper,
    ImageRouter imageRouter,
    TraderConfig traderConfig,
    RagfairConfig ragfairConfig,
    InsuranceConfig insuranceConfig,
    TemplateTable templateTable,
    LocaleTable localeTable,
    GlobalTable globalTable,
    TradersTable tradersTable,
    ISptLogger<TraderFactory> logger,
    ModConfigService modConfigService,
    ItemCategoryService itemCategoryService,
    FluentTraderAssortCreator assortCreator,
    AddCustomTraderHelper addCustomTraderHelper
    ) : IOnLoad
{
    private string PathToMod => modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
    private readonly string RoublesString = Money.ROUBLES.ToString();

    public static readonly List<MongoId> SecureContainerIds =
    [
        ItemTpl.SECURE_CONTAINER_ALPHA,
        ItemTpl.SECURE_CONTAINER_BETA,
        ItemTpl.SECURE_CONTAINER_BOSS,
        ItemTpl.SECURE_CONTAINER_EPSILON,
        ItemTpl.SECURE_CONTAINER_GAMMA,
        ItemTpl.SECURE_CONTAINER_GAMMA_TUE,
        ItemTpl.SECURE_CONTAINER_KAPPA,
        ItemTpl.SECURE_CONTAINER_KAPPA_DESECRATED,
        ItemTpl.SECURE_CONTAINER_THETA,
        ItemTpl.SECURE_DEVELOPER_SECURE_CONTAINER,
        ItemTpl.SECURE_TOURNAMENT_SECURED_CONTAINER,
        ItemTpl.SECURE_WAIST_POUCH
    ];

    /// <summary>
    /// SPT 保险流程使用的对话键及其内置本地化消息键。
    /// 与 SPT 原版商人一样，战斗后流程会直接按这些键读取消息模板。
    /// </summary>
    private static readonly Dictionary<string, string[]> InsuranceDialogueTemplates = new()
    {
        ["insuranceStart"] = ["5914452286f77449d8414ec3 0"],
        ["insuranceFound"] = ["58fe0e3a86f774725a56b846 0"],
        ["insuranceFailed"] = ["595f997086f77476ca48057e 0"],
        ["insuranceFailedLabs"] = ["595f997086f77476ca48057e 0"],
        ["insuranceFailedLabyrinth"] = ["595f997086f77476ca48057e 0"],
        ["insuranceExpired"] = ["5900a72a86f7742d9d0593c3 0"],
        ["insuranceComplete"] = ["59008bd986f7745c295b5fae 0"]
    };


    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        foreach (TraderData traderData in TraderConfigs.AllTraderConfigs)
        {
            try
            {
                ModTraderConfig modTraderConfig = modConfigService.Traders[traderData.Id];
                if (!modTraderConfig.Enabled)
                {
                    continue;
                }
                AddTrader(modTraderConfig.AsTraderBase(traderData), traderData);
            }
            catch (Exception e)
            {
                logger.Error($"[AllGoodsTrader] Add Trader({traderData.Id}) Error:", e);
            }
        }
        logger.Info("[AllGoodsTrader] Mod Loaded");
        return Task.CompletedTask;
    }

    public void AddTrader(TraderBase traderBase, TraderData traderData)
    {
        // Create a helper class and use it to register our traders image/icon + set its stock refresh time
        imageRouter.AddRoute(traderBase.Avatar!.Replace(".png", ""), System.IO.Path.Combine(PathToMod, traderData.AvatarFilePath));
        addCustomTraderHelper.SetTraderUpdateTime(traderConfig, traderBase, timeUtil.GetHoursAsSeconds(1), timeUtil.GetHoursAsSeconds(2));

        // Add our trader to the config list, this lets it be seen by the flea market
        ragfairConfig.Traders.TryAdd(traderBase.Id, true);

        // Add our trader (with no items yet) to the server database
        // An 'assort' is the term used to describe the offers a trader sells, it has 3 parts to an assort
        // 1: The item
        // 2: The barter scheme, cost of the item (money or barter)
        // 3: The Loyalty level, what rep level is required to buy the item from trader
        addCustomTraderHelper.AddTraderWithEmptyAssortToDb(traderBase);

        // 自定义商人初始时 Dialogue 为空，而保险流程会直接索引这些键
        AddInsuranceDialogues(traderBase);

        // Add localization text for our trader to the database so it shows to people playing in different languages
        AddTraderToLocales(traderData);


        List<TemplateItem> itemsToAdd = itemCategoryService.GetItemTemplate(traderData.BaseClasses);

        long successSecureCount = 0;
        if (traderData.Id == TraderConfigs.MiscTrader.Id)
        {
            foreach (MongoId secureContainerId in SecureContainerIds)
            {
                if (templateTable
                        .Items.TryGetValue(secureContainerId, out TemplateItem? templateItem))
                {
                    itemsToAdd.Add(templateItem);
                    successSecureCount++;
                }
            }
            logger.Debug($"成功添加安全箱容器到Trader({traderBase.Id}){successSecureCount}个, 成功率: {(successSecureCount) / SecureContainerIds.Count:P2}");
        }

        List<Item> complexItems = [];

        long successSpecialItems = 0;
        long successHasSlotsItems = 0;
        long successCommonItems = 0;

        foreach (TemplateItem templateItem in itemsToAdd)
        {
            complexItems.Clear();
            complexItems.Add(new Item
            {
                Id = new MongoId(),
                Template = templateItem.Id,
                ParentId = DefaultParentIdAndSlotId,
                SlotId = DefaultParentIdAndSlotId
            });
            if (HandleSpecialItems(complexItems, templateItem))
            {
                successSpecialItems++;
                assortCreator.Export(traderBase.Id);
                continue;
            }

            // 原版商人的配件都是独立散件；配件若预装必填子件，会改变占格并触发客户端 RevalidateSpaceBuffer。
            bool isWeaponMod = itemHelper.IsOfBaseclass(templateItem.Id, BaseClasses.MOD);
            if (!isWeaponMod && itemHelper.ItemHasSlots(templateItem.Id))
            {
                itemHelper.AddChildSlotItems(complexItems, templateItem, requiredOnly: true);
                double price = 0;
                foreach (Item complexItem in complexItems)
                {
                    price += itemCategoryService.GetItemPrice(complexItem.Template);
                }
                if ((int)price <= 0)
                {
                    logger.Warning($"[AllGoodsTrader] Item(Id={templateItem.Id} with child) Price must be greater than 0. (Any child price == 0 or cant add child to root item)");
                    continue;
                }

                successHasSlotsItems++;
                assortCreator
                    .CreateComplexAssortItem(complexItems)
                    .AddUnlimitedStackCount()
                    .AddMoneyCost(Money.ROUBLES, (int)price)
                    .AddLoyaltyLevel(1)
                    .Export(traderBase.Id);
            }
            else
            {
                double price = itemCategoryService.GetItemPrice(templateItem.Id);
                if ((int)price <= 1e-3)
                {
                    logger.Debug($"[AllGoodsTrader] Item(Id={templateItem.Id}) Price must be greater than 0.");
                    continue;
                }

                successCommonItems++;
                AllowSoldAmmoInRaid(templateItem.Id);
                assortCreator
                    .CreateSingleAssortItem(templateItem.Id)
                    .AddUnlimitedStackCount()
                    .AddMoneyCost(RoublesString, (int)price)
                    .AddLoyaltyLevel(1)
                    .Export(traderBase.Id);
            }
        }

        logger.Debug($"[AllGoodsTrader] 为商人Trader({traderBase.Id})添加物品成功率: " +
                     $"{(double)(successCommonItems + successHasSlotsItems + successSpecialItems) / itemsToAdd.Count:P4}\n" +
                     $"\t{{ 普通物品: ({successCommonItems}), 有槽位物品: {successHasSlotsItems}, 特殊物品: {successSpecialItems} }} / 总物品: {itemsToAdd.Count}");
    }

    /// <summary>
    /// 处理特殊插槽物品
    /// </summary>
    /// <param name="items">只有一个根物体的列表</param>
    /// <param name="templateItem">根物品模板</param>
    /// <returns>是否是特殊物品</returns>
    public bool HandleSpecialItems(List<Item> items, TemplateItem templateItem)
    {
        // 火箭筒
        if (templateItem.Id == ItemTpl.ROCKETLAUNCHER_RSHG2_725MM_ROCKET_LAUNCHER)
        {
            double priceRocket725Shg2 =
                itemCategoryService.GetItemPrice(ItemTpl.ROCKET_725_SHG2)
                + itemCategoryService.GetItemPrice(ItemTpl.ROCKETLAUNCHER_RSHG2_725MM_ROCKET_LAUNCHER);

            if ((int)priceRocket725Shg2 <= 0)
            {
                logger.Error("[AllGoodsTrader] ItemTpl.ROCKET_725_SHG2 with child price = 0");
                return false;
            }

            items.Add(new Item
            {
                Id = new MongoId(),
                Template = ItemTpl.ROCKET_725_SHG2,
                ParentId = items[0].Id.ToString(),
                SlotId = "patron_in_weapon"
            });

            assortCreator
                .CreateComplexAssortItem(items)
                .AddUnlimitedStackCount()
                .AddMoneyCost(Money.ROUBLES, (int)priceRocket725Shg2)
                .AddLoyaltyLevel(1);

            logger.Debug($"处理火箭发射器{templateItem.Id}结果: {items.Count == 2}");

            return true;
        }

        // 弹药盒
        if (itemHelper.IsOfBaseclass(templateItem.Id, BaseClasses.AMMO_BOX))
        {
            if (templateItem.Properties == null || templateItem.Properties.StackSlots == null)
                return false;
            var parentId = items[0].Id.ToString();
            double price = itemCategoryService.GetItemPrice(templateItem.Id);
            foreach (StackSlot stackSlot in templateItem.Properties.StackSlots)
            {
                if (stackSlot.Properties == null || stackSlot.Properties.Filters == null || stackSlot.MaxCount == null) continue;
                foreach (SlotFilter filter in stackSlot.Properties.Filters)
                {
                    if (filter.Filter == null) continue;
                    foreach (MongoId ammoTpl in filter.Filter)
                    {
                        price += itemCategoryService.GetItemPrice(ammoTpl);
                        var ammoInner = new Item
                        {
                            Id = new MongoId(),
                            Template = ammoTpl,
                            ParentId = parentId,
                            SlotId = "cartridges",
                            Location = new ItemLocationOrIndex(0),
                            Upd = new Upd
                            {
                                StackObjectsCount = stackSlot.MaxCount
                            },
                        };
                        // logger.Debug($"[AllGoodsTrader] 已添加弹药盒的弹药: {ammoInner}\n");
                        items.Add(ammoInner);
                        // logger.Info($"[AllGoodsTrader] 弹药盒的弹药ID(Tpl: {ammoTpl}, dynamicId: {ammodynamicId})\n\t在assort中的数量: {assort.Items.Count(x => x.Id == ammoInner.Id)}\n");
                    }
                }
            }

            if ((int)price <= 0)
            {
                logger.Error($"[AllGoodsTrader] AMMO_BOX({templateItem.Id}) with child price = 0");
                return false;
            }

            assortCreator
                .CreateComplexAssortItem(items)
                .AddUnlimitedStackCount()
                .AddMoneyCost(Money.ROUBLES, (int)price)
                .AddLoyaltyLevel(1);

            // 这一句不隐藏太卡了
            // logger.Debug($"处理弹药盒{templateItem.Id}结果: {items.Count == 2}"); // \n```json\n{jsonUtil.Serialize(items, true)}\n```

            return true;
        }

        return false;
    }

    /// <summary>
    /// SPT 5.0 为部分弹药设置了藏身处携带上限（例如酸绿信号弹为 0），
    /// 但本模组的商人仍会出售这些弹药。将此类弹药的藏身处上限恢复到战局上限，
    /// 避免购买后无法装填或带入战局；仅在配置开启时生效，默认保留游戏原版限制。
    /// </summary>
    private void AllowSoldAmmoInRaid(MongoId itemTemplateId)
    {
        if (!modConfigService.Config.AllowRestrictedAmmoInRaid)
        {
            return;
        }

        if (!itemHelper.IsOfBaseclass(itemTemplateId, BaseClasses.AMMO))
        {
            return;
        }

        RestrictionsInRaid? restriction = globalTable.Configuration.RestrictionsInRaid
            .FirstOrDefault(x => x.TemplateId == itemTemplateId);
        if (restriction is null || restriction.MaxInLobby > 0 || restriction.MaxInRaid <= 0)
        {
            return;
        }

        double previousMaxInLobby = restriction.MaxInLobby;
        restriction.MaxInLobby = restriction.MaxInRaid;
        logger.Debug($"[AllGoodsTrader] 已将 {itemTemplateId} 的藏身处携带上限从 {previousMaxInLobby} 调整为 {restriction.MaxInLobby}，使其可带入战局");
    }

    /// <summary>
    /// 为启用保险服务的商人补齐原版商人具备的保险对话模板。
    /// </summary>
    private void AddInsuranceDialogues(TraderBase traderBase)
    {
        if (traderBase.Insurance?.Availability != true)
        {
            return;
        }

        Trader? trader = tradersTable.GetTrader(traderBase.Id);
        if (trader is null)
        {
            logger.Error($"[AllGoodsTrader] 无法为商人 {traderBase.Id} 添加保险对话模板：未找到商人数据");
            return;
        }

        foreach ((string dialogueKey, string[] messageLocaleIds) in InsuranceDialogueTemplates)
        {
            trader.Dialogue[dialogueKey] = [.. messageLocaleIds];
        }

        // SPT 对未登记商人会逐件警告并回退到 75%，这里显式登记相同回退值，避免刷警告
        insuranceConfig.ReturnChancePercent.TryAdd(traderBase.Id, 75);
        logger.Info($"[AllGoodsTrader] 已为商人 {traderBase.Id} 添加 {InsuranceDialogueTemplates.Count} 个保险对话模板");
    }

    public void AddTraderToLocales(TraderData traderData)
    {
        if (traderData.Locales.Count <= 0)
        {
            logger.Critical($"[AllGoodsTrader] No locales found for trader: {traderData.Id}");
            return;
        }
        Dictionary<string, LazyLoad<GlobalLocaleDictionary>> locales = localeTable.Global;
        MongoId newTraderId = traderData.Id;
        foreach ((string localeKey, LazyLoad<GlobalLocaleDictionary> localeKvP) in locales)
        {
            // We have to add a transformer here, because locales are lazy loaded due to them taking up huge space in memory
            // The transformer will make sure that each time the locales are requested, the ones added below are included
            string localKey = traderData.Locales.ContainsKey(localeKey) ? localeKey : TraderData.DefaultLocale;

            if (!traderData.Locales.ContainsKey(localKey))
            {
                localKey = traderData.Locales.Keys.First();
            }

            TraderLocales traderLocales = traderData.Locales[localKey];

            localeKvP.AddTransformer(lazyloadedLocaleData =>
            {
                lazyloadedLocaleData!.Add($"{newTraderId} FullName", traderLocales.Name);
                lazyloadedLocaleData.Add($"{newTraderId} FirstName", traderLocales.Nickname);
                lazyloadedLocaleData.Add($"{newTraderId} Nickname", traderLocales.Nickname);
                lazyloadedLocaleData.Add($"{newTraderId} Location", traderLocales.Location);
                lazyloadedLocaleData.Add($"{newTraderId} Description", traderLocales.Description);
                return lazyloadedLocaleData;
            });
        }
    }

    private const string DefaultParentIdAndSlotId = "hideout";
}
