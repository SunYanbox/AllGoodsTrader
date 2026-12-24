using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace AllGoodsTrader.Services;

/// <summary>
/// 物品分类服务
/// 用于按分类筛选物品
/// </summary>
[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.TraderRegistration + 1)]
public sealed class ItemCategoryService(
    ItemHelper itemHelper,
    TemplateTable templateTable,
    ModConfigService modConfigService,
    RagfairController ragfairController)
{
    /// <summary>
    /// 根据模组配置获取物品价格
    /// </summary>
    /// <param name="itemTplId">物品的模板Id</param>
    /// <returns></returns>
    public double GetItemPrice(MongoId itemTplId)
    {
        double? handbookPrice = itemHelper.GetItemPrice(itemTplId);
        double? ragfairPrice = ragfairController.GetItemMinAvgMaxFleaPriceValues(new GetMarketPriceRequestData
        {
            TemplateId = itemTplId
        }).Avg;

        double? basePrice = modConfigService.Config.PriceMode switch
        {
            "Handbook" => handbookPrice,
            "AvgRagfair" => ragfairPrice,
            _ => GetMinValue(handbookPrice, ragfairPrice)  // 默认模式：取最小值
        };

        return (basePrice ?? 0) * (modConfigService.Config.PriceModify ?? 1.0);

        // 获取两个可空值中的最小值，如果其中一个为 null 则返回另一个，都为 null 则返回 null
        double? GetMinValue(double? a, double? b)
        {
            return a switch
            {
                null when b == null => null,
                null => b,
                _ => b == null ? a : Math.Min(a.Value, b.Value)
            };
        }
    }

    /// <summary>
    /// 获取指定分类下的所有物品模板
    /// </summary>
    public List<TemplateItem> GetItemTemplate(List<MongoId> categoryIds)
    {
        // SPT 5.0 重排了物品分类；按完整父级链匹配，避免只查直接 Parent 漏掉改挂到新分类的物品
        return templateTable.Items.Values
            .Where(item =>
                itemHelper.IsOfBaseclasses(item.Id, categoryIds)
                && itemHelper.IsValidItem(item)
            )
            .ToList();
    }
}
