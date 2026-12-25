# Merchant Data File Overview / 商人数据文件概述

`traders/{merchant_id}.json`：需要时复制 `data.jsonc` 作为模板，但需要去掉其中的注释。

## Mod Config / 模组全局配置

`config.json` 保存所有商人共用的全局配置：

```jsonc
{
  // Price multiplier applied to every computed item price (null is treated as 1.0).
  // 所有物品计算价格的最终倍率（null 按 1.0 处理）
  "priceModify": 1.2,

  // Base price source: "Handbook" uses handbook price, "AvgRagfair" uses average flea market price, and any other value (including the default "auto") uses the lower of the two. Values are case-sensitive.
  // 基础价格来源："Handbook" 使用手册价格，"AvgRagfair" 使用平均跳蚤价格，其他值（包括默认的 "auto"）取两者中的较低价格。区分大小写。
  "priceMode": "auto",

  // Preserve vanilla carried-in-raid restrictions by default. Set to true to restore MaxInLobby to MaxInRaid for ammunition sold by this mod whose vanilla MaxInLobby is 0, allowing it to be carried into raids (for example, Acid Green flare cartridges in SPT 5.0).
  // 默认保留游戏原版带入战局限制。设为 true 时，本模组出售的、原版藏身处携带上限（MaxInLobby）为 0 的弹药会把 MaxInLobby 恢复为 MaxInRaid，从而可带入战局（例如 SPT 5.0 的酸绿信号弹）。
  "allowRestrictedAmmoInRaid": false
}
```

修改配置后需要重启服务端才能生效。

## Default Trader Config / 商人默认配置

```jsonc
{
  // Is this trader enabled? / 是否启用此商人
  "enabled": true,
  
  // Is repair function enabled? / 是否启用维修功能
  "availableRepair": false,
  
  // Is insurance function enabled? / 是否启用保险功能
  "availableInsurance": false,
  
  // Overridable properties (Incorrect rewriting may cause the mod to overwrite all data with default values; backup before each modification): / 可重写属性 (重写的数据有误会导致模组使用默认值覆盖所有数据，每次修改前建议备份):
  
  // Default settings for 'insurance' are used only if not manually set / 没有手动设置 `insurance` 时才会使用 `availableInsurance` 对应的默认设置
  "insurance": {
    "availability": false,
    "excluded_category": [],
    "max_return_hour": 0,
    "max_storage_time": 99,
    "min_payment": 0,
    "min_return_hour": 0
  },
  
  // Default settings for 'repair' are used only if not manually set / 没有手动设置 `repair` 时才会使用 `availableRepair` 对应的默认设置
  "repair": {
    "availability": false,
    "currency": "5449016a4bdc2d6f028b456f",
    "currency_coefficient": 1,
    "excluded_category": [
      "5447e1d04bdc2dff2f8b4567"
    ],
    "excluded_id_list": [],
    "quality": "0"
  }
  // Other properties omitted / 其他属性省略
}
```

## WeaponsTrader / 武器配件商人

`traders/68dcbdecd6e04c263b42f6ba.json`

## GearTrader / 装备商人配置

`traders/68e24cdc607f5c9ae44c27b1.json`

Default Config / 默认配置:

- `availableRepair`: true
- `availableInsurance`: true

## ConsumablesTrader / 消耗品商人配置

`traders/68e24cd2607f5c9ae44c27b0.json`

## MiscTrader / 杂物商人配置

`traders/68e24cdc607f5c9ae44c27b2.json`
