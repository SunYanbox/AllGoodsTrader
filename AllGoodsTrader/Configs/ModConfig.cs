using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace AllGoodsTrader.Configs;

public sealed record ModConfig
{
    /// <summary> 价格修正 </summary>
    [JsonPropertyName("priceModify")]
    [UsedImplicitly]
    public double? PriceModify { get; set; } = 1.2d;
    /// <summary>
    /// 基础价格计算方式: <br />
    /// - Handbook: 仅手册价格 <br />
    /// - AvgRagfair: 平均跳蚤价格 <br />
    /// - Auto: Min(手册价格, 平均跳蚤价格)
    /// </summary>
    [JsonPropertyName("priceMode")]
    [UsedImplicitly]
    public string? PriceMode
    {
        get => _priceMode ?? PriceModeEnum.Auto;
        set
        {
            _priceMode = value switch
            {
                PriceModeEnum.Handbook => PriceModeEnum.Handbook,
                PriceModeEnum.AvgRagfair => PriceModeEnum.AvgRagfair,
                _ => PriceModeEnum.Auto
            };
        }
    }


    [JsonIgnore] private string? _priceMode;

    /// <summary>
    /// 是否允许本模组出售的、原版藏身处携带上限为 0 的弹药带入战局。
    /// 开启后，仅对这类弹药将 MaxInLobby 恢复为 MaxInRaid；默认关闭以保留游戏原版限制。
    /// </summary>
    [JsonPropertyName("allowRestrictedAmmoInRaid")]
    [UsedImplicitly]
    public bool AllowRestrictedAmmoInRaid { get; set; } = false;
}
