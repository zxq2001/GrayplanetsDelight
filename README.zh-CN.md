# 灰星乐事

[English](https://github.com/zxq2001/GrayplanetsDelight#readme-ov-file) | **简体中文**

**2.2.0** · Casualties Unknown 烹饪模组 · [更新日志](CHANGELOG.md#简体中文) · [MITNC-1.0](LICENSE)

把食物制作变成可以亲手操作的小游戏。切菜、煎饼、揉面，或烤串。角色智力、配方难度和操作成绩共同影响成品的品质与词条。

- **13 种配方支持小游戏**。肉汤和精制果汁共用搅拌玩法。用锅煮水需要控制火候，熬脂肪还要先切肉。
- **食物与饮品品质**。保留原物品 ID，支持饮品混合和存档。
- **肢体与事故**。肢体状态会改变操作手感。事故、伤害和断肢影响可以分别配置。
- **联机与批量制作**。已在隔离环境中测试 Together 5.5.9–5.5.11 和 QoL Unknown 1.1.9。
- **锅具**。制作或购买一口锅，用来过滤地下水、熬制脂肪和提高烹饪品质。

## 从源码构建

目标框架为 `netstandard2.1`，已用 .NET SDK 10.0.402 验证。仓库不分发游戏或第三方 DLL。构建前请在游戏目录安装 BepInEx 5、CUCoreLib 1.2.1 和 Together 5.5.9–5.5.11。Together 提供编译引用，单机运行时可不安装。QoL Unknown 为可选模组，构建时无需安装。

在仓库根目录打开 PowerShell，将示例路径换成包含 `CasualtiesUnknown.exe` 的目录。

```powershell
$game = 'C:\Games\Casualties Unknown'
dotnet build -c Release "-p:GameDir=$game"
```

也可以设置环境变量 `CASUALTIESTOGETHER_GAME_PATH`，然后运行 `dotnet build -c Release`。如遇缺少程序集，请对照 [项目文件](GrayplanetsDelight.csproj) 检查以下位置。

| 目录 | 所需文件 |
| --- | --- |
| `CasualtiesUnknown_Data/Managed/` | 游戏、Unity、TextMeshPro 和 Newtonsoft.Json 程序集 |
| `BepInEx/core/` | `BepInEx.dll`、`0Harmony.dll` |
| `BepInEx/plugins/` | `CUCoreLib.dll` |
| `BepInEx/plugins/Together/` | `CasualtiesMP.dll`、`LiteEntitySystem.dll`、`LiteNetLib.dll` |

构建产物为 `bin/Release/netstandard2.1/GrayplanetsDelight.dll`。默认配置与厨房贴图已嵌入 DLL，无需额外复制 `Resources/`。

## 安装与使用

安装前请确保游戏目录安装 BepInEx 5、CUCoreLib 1.2.0+

1. 退出游戏，将 `GrayplanetsDelight.dll` 放入 `BepInEx/plugins/`。升级时请先移出重复副本。联机时房主与客户端使用同一版本。
2. 启动后在 `BepInEx/LogOutput.log` 查找 `Grayplanet's Delight 2.2.0 ready`。初次启动自动创建配置。调整配置后需重启游戏。

## 锅与锅制配方

锅（`gpd_cookingpot`）可以放在皮带中。容量 1500 mL，空重 1.5u，满重 2.5u，每口饮用 100 mL。暴露在环境流体中时按原版机制自动收集，放进背包、皮带等容器后停止收集。商人可能出售空锅，基础价格为 20。锅不加入自然掉落。

| 制作 | 智力 | 消耗材料 | 工具要求 |
|---|---:|---|---|
| 锅（工具栏） | 8 | 废料板 ×3、废料管 ×1、木板 ×1、生化流体 20 mL | 可捶打 1、可切割 1 |
| 水（锅，500ml） | 3 | 地下水 500 mL，原锅过滤时用锅内全部地下水 | 锅、热源 0.5 |
| 脂肪（锅，300ml） | 10 | 肉类 ×2，每份剩余耐久至少 20% | 锅、热源 1、可切割 0.5 |

**选锅和续装。** 锅内只有 500～1500 mL 地下水时，直接过滤整锅。例如环境收集到 600 mL，正常产量就是 600 mL 过滤水。使用外部地下水时，每次过滤 500 mL，可用空锅或已有最多 1000 mL 过滤水的锅。熬脂肪每次产出 300 mL，可用空锅或已有最多 1200 mL 脂肪的锅。目标锅不能混装。智力不足仍可能减产或失败。

原锅过滤优先，然后优先续装，再选空锅。同类候选按制作材料列表顺序选择。开启 `ProtectHighQualityDrinks` 后，已有精品及以上液体的锅排在空锅之后。锅留在原位，分批制作逐份检查容量。原有液体不参与继承，只在装入后按实际体积混合。

**品质**随两道锅制配方的操作分结算。关闭小游戏时按 60 分结算。锅制脂肪继承两份肉的词条。原版 50 mL 过滤水和 100 mL 脂肪跳过小游戏和品质计算，既不抽取也不继承词条。已有液体保留原有效果。

**锅具加成。** 肉汤、精制果汁、煎饼、干肉饼四种小游戏可选用锅。手持、随身收纳或附近可拾取的锅均有效，装有液体也算。小游戏显示浅绿色提示，实际结算时重新判定。严重失误取消本次加成。锅制过滤水和锅制脂肪自带一次加成。多锅不叠加，继承词条和负面等级概率不变。

房主控制 `[CookingPot]` 配置，联机请使用相同构建的 DLL。概率项按百分点填写。正面总概率仍受原上限约束，Ⅱ、Ⅲ级的增量从Ⅰ级扣除，Ⅳ级的增量从Ⅲ级扣除。

| 设置 | 默认值 | 作用 |
|---|---:|---|
| EnablePotBonus | true | 启用锅具加成 |
| PotPositiveBonus | 5 | 正面概率 |
| PotTier2Bonus | 2 | 正面Ⅱ级概率 |
| PotTier3Bonus | 4 | 正面Ⅲ级概率 |
| PotTier4Bonus | 0.5 | 操作分至少 95 时的正面Ⅳ级概率 |
| PotDetectionRadius | 10 | 地面检测半径，最大 10，0 仅检查随身物品 |

## 语言与翻译

简体中文和英语（英语使用AI翻译）已内置。在 `BepInEx/config/zxq.cu.grayplanetsdelight.cfg` 中修改以下设置后重启游戏。

```ini
[Localization]
Language = Auto
```

- `Auto` 跟随游戏。填 `EN`、`zh-CN` 或语言包代码可以单独指定模组语言。
- 自定义翻译请复制 [EN.json](Resources/Locales/EN.json)，保留 `other`、所有键名和每条文本的占位符。可调整 `{0}`、`{1}`、`{2}` 的顺序。使用纯文本，不添加富文本标签。
- 例如俄语包保存为 `BepInEx/config/CUCoreLib/Locales/RU-zxq.cu.grayplanetsdelight.json`，编码 UTF-8。语言代码应与游戏语言文件名一致。也可手动指定 `Language = RU`。你也可以联系我，让我把你翻译的文本加入到mod中。
- 可以只翻译部分条目。地区语言包优先，缺失内容尝试基础语言，再回退到英语。无效占位符或空文本会回退到英语。检查 BepInEx 日志排查语言包问题。字形取决于游戏字体。
- 已在 `Balance.json` 手动改名的品质或词条会保留自定义名称。恢复默认名称即可使用语言包。游戏本体的物品名仍由游戏决定。

### 食材继承与灰星珍馐

每份实际消耗的固体食材独立贡献词条。液体只取配方消耗的成分，同种液体按实际用量合并为一份。工具不参与。一次配方产出的同类成品共享结果，QoL 连续制作时逐份计算。翻锅和烫伤的低分仍影响新抽取的词条，原料正常继承。

原料和新抽词条一起按属性分组。正负两侧分别从低级开始，两条同级升一级，可连续升级。每侧取剩余最高级，正负相减，平级抵消，最后正面封顶Ⅳ、负面封顶Ⅲ。例如两条扎实Ⅳ临时升到Ⅴ，遇到空心Ⅲ留下扎实Ⅱ。继承不占抽取槽，最多保留八组。不会腐坏的成品舍弃耐放和易腐。

**灰星珍馐**要求净分至少 25 且有正面Ⅳ级词条。灰星珍馐和Ⅳ级词条显示金色。操作分 95～100 时，每条新抽正面词条从原Ⅲ级概率中划出 0.5～3 个百分点给Ⅳ级，每分增加 0.5 个百分点。下表为Ⅳ级默认值。

| 词条 | 效果 | 分数 |
|---|---|---:|
| 扎实 / 多汁 | 对应恢复量 +100% | 15 |
| 耐放 | 腐坏速率 −90% | 8 |
| 美味 / 提神 | 情绪值 +6 / 精力 +12 | 10 |
| 暖胃 | 核心体温 +1°C，上限 37°C | 6 |
| 营养均衡 | 增重量最多调整 ±150%，超重可减重 | 6 |
| 易消化 | 反胃程度 −8 | 8 |

缺少对应基础恢复量时，扎实和多汁改为每口或每 100 mL 加 0.5 / 1 / 2 / 4 点，空心和偏干扣 0.5 / 1 / 2 点。无基础增重时，营养均衡按体重偏移调整最多 ±0.1 / 0.2 / 0.3 / 0.6 点，营养不足扣 0.05 / 0.1 / 0.2 点。

**液体**按每 100 mL 的效果就近评级，零和Ⅰ级之间也取中点，相等取高档。扎实和多汁从 7.5%、22.5%、40%、75% 开始计为Ⅰ至Ⅳ级。更低的效果保留但不计分。旧液体按原浓度评级。混合后多汁 +25% 为Ⅱ级，饮用仍为 +25%，继承到有补水量的新成品时按Ⅱ级赋予 +30%。展开说明可看各成分的词条名和等级。

### 操作分与词条强度

下表为划出Ⅳ级概率前的分布，每条词条先判定正负，再按对应列抽取等级。中间分数线性插值。例如 90 分时，正面词条有 35% 为Ⅲ档，负面词条有 7.5% 为Ⅲ档。正面概率已达上限时，强度仍受成绩影响。

智力 10 及以下时，前三槽独立抽取，概率为 80%、50%、20%。此后智力每升一级各增加 2 个百分点，上限分别为 100%、80%、50%。智力 15 时第四槽以 10% 概率开启，此后每级增加 5 个百分点，最高 60%。同组属性不会重复，所有槽位都可能抽到负面词条。

营养均衡按进食者当前的体重偏移调整本次增重量。偏移为 0 时无修正，低于 0 时多增重，高于 0 时少增重。修正随偏移线性变化，在 ±50 时达到上限，Ⅰ / Ⅱ / Ⅲ级分别为 33% / 66% / 100%。营养不足仍固定减少增重量。旧食物的营养丰富按原等级转为营养均衡，已混合的饮品保留原浓度。

耐放Ⅰ / Ⅱ / Ⅲ使腐坏速率降低 30% / 50% / 70%，易腐则提高 50% / 100% / 200%，品质分分别为 ±1 / ±2 / ±4。

| 操作分 | 正面Ⅰ / Ⅱ / Ⅲ | 负面Ⅰ / Ⅱ / Ⅲ | 正面概率修正（百分点） |
|---:|---|---|---:|
| 0 | 84% / 15% / 1% | 10% / 20% / 70% | −40 |
| 20 | 70% / 24% / 6% | 20% / 35% / 45% | −25 |
| 40 | 55% / 33% / 12% | 30% / 40% / 30% | −10 |
| 60 | 45% / 35% / 20% | 45% / 35% / 20% | 0 |
| 80 | 35% / 35% / 30% | 55% / 35% / 10% | +5 |
| 100 | 25% / 35% / 40% | 65% / 30% / 5% | +10 |

表中为默认值。60 分这一行沿用 `Balance.json` 的 `tierWeights`。未触发小游戏的制作也使用该行。操作分只在生成时参与抽取，已有食物不重抽。

固体每次实际吃下后结算一次固定效果。饮品按实际毫升结算。同种液体按实收量加权，普通液体以零效果参与，正负相抵。异种成分分别保存，整口汇总固定效果后再限制属性边界。50 mL 提神Ⅰ提供 1 精力，再加 50 mL 普通水，喝完整瓶仍合计 1。混合饮品默认列净效果，按提示框宽度换行，每行最多三项。暖胃最多回到 37°C。提示中的数值为理论值，角色特性和属性上下限会影响实际收益。

## 烹饪小游戏

在制作栏选中一份或一批成品，点击制作。支持两道锅制配方、液体 `soup`、`producejuice`、`refinedjuice`、固体 `pancake`、`foliagemeal`、`pemmican`、`bread`、`nutrientbar`、`burger`、`cookedanimalflesh` 和预装液体的 `bowlofcereal`。食品配置和配方黑名单仍然有效。

- **水（锅，500ml）** 长按或连点攻击键升温，松开降温。指针在竖条的白区内累计 **3 秒**即可完成。离开白区会保留进度。智力越高，白区越宽。白区会缓慢移动，随进度缩窄。熬煮用时越短，控火分越高。
- **脂肪（锅，300ml）** 从圆圈沿虚线向右横切两刀，每刀都切穿两块肉。等肉块自动排成一列后，向下纵切一刀。碎肉落锅后重新按下攻击键，开始控火。白区内累计 **5 秒**即可完成。刀工占 30%，控火占 70%。切肉和落锅不计入熬煮用时。

攻击键默认为鼠标左键。需要手部操作的步骤使用角色的原版爪子，搅拌跟随惯用手，煎饼固定在右下角。按 Esc 或物品交互键取消，窗口失焦或角色昏迷也会中断。中断不提交材料。完成后才会重新检查材料并执行正常制作。

## 配置

`BepInEx/config/zxq.cu.grayplanetsdelight.cfg` 下有以下选项。

| 选项 | 默认 | 用途 |
|---|---|---|
| Enabled | true | CookingAccidents 分组总开关，关闭仍保留小游戏和正常评分 |
| EnableInjuries | true | 关闭只免除烹饪事故伤害，保留事故动画、取消、低分和减产 |
| EnableCuts | true | 干肉饼切割事故 |
| EnableBurns | true | 两种饼和篝火的烫伤事故，关闭也免除翻锅烫伤 |
| EnableBluntInjuries | true | 扳手砸伤事故 |
| EnablePotSpill | true | 撞锅与翻锅，独立于烫伤开关 |
| EnableDoughTear | true | 面团撕裂 |
| DamageMultiplier | 1 | 皮肤、肌肉、疼痛倍率，范围 0～5 |
| BleedingMultiplier | 1 | 割伤流血倍率，范围 0～5 |
| AccidentSensitivity | 1 | 0.25～2，越高越容易碰到副手、累积热量、翻锅及撕裂。两种饼固定满条判定 |
| SpillLossMin / SpillLossMax | 0.3 / 0.7 | 随机损失比例，范围 0～1，填反自动交换 |
| EnableLimbVisuals | true | CookingLimbSystem 分组，显示原版残肢贴图 |
| EnableLimbPenalties | true | 启用断肢的额外物理影响，关闭后保留单手收边布局 |
| LimbPenaltyMultiplier | 1 | 额外物理影响倍率，范围 0～2，0 关闭 |
| CookingMinigames | true | 关闭后保留食物品质系统，制作时跳过小游戏 |
| ProtectHighQualityDrinks | false | 打开后，制作自动补瓶时，若新旧任一方为精品及以上且效果不同，跳过该瓶。手动倒液照常混合。没有合适旧瓶时会使用原版临时瓶，约 300 秒后销毁，请及时转存。混合液体也参与评级 |
| InferLegacyBlueprints | true | 旧档缺插件记录时，基础难度大于零且现为零的配方视为已读。其他模组也会清零时可关闭 |
| ExportRecipes | false | 进局初始化配方后，在下方目录生成 Recipes.export.json，供配置配方黑名单 |
| LogCrafts | false | 记录制作概率、品质分等诊断信息 |

`BepInEx/config/GrayplanetsDelight/` 下的 `Balance.json` 控制概率、词条、分数和等级，`Foods.json` 包含成品表、特殊容器饮用量和配方黑名单。旧配置中的 `previewLimit`、`reservePenaltySlot` 和 `showAllOnExpand` 已停用。变更抽取参数只影响以后制作的物品。已生成的词条保留原数值及分数。请保持所有玩家的单位体积、品质阈值和词条定义一致。

### 其他模组如何接入

在该目录放一个 UTF-8 的 `example.food.json`。扩展文件按文件名顺序读取，同一成品以后读入的规则为准。已收录的成品通过原版或 Together 制作流程产出时直接生效。独立工作台若完全绕开这些生成函数，需要额外对接。

```json
{
  "items": {
    "example_meal": { "effects": ["hunger", "hydration", "decay", "nutrition"] }
  },
  "liquids": {
    "example_tea": {
      "groups": ["hydration", "taste", "energy", "temperature"],
      "hunger100": 0, "water100": 8
    }
  },
  "sipMl": { "example_cup": 50 }
}
```

- `effects` 填实际基础能力，自动允许口味和温度，有饱食时再开放精力和消化。`groups` 可直接指定全部可抽组。八组依次为 hunger、hydration、decay、taste、energy、temperature、nutrition、digestion。液体不抽腐坏，固体须本身存在腐坏速度。禁用某项可设为 `{"enabled": false}`。
- `hunger100` 和 `water100` 供显示计算，单位为每 100 mL 的基础正恢复量。实际结算依据游戏 Eat / Drink 回调。自定义脚本直接修改属性时无法自动套用相对倍率。
- `recipeBlacklist` 按产物和完整材料清单匹配，忽略材料排列及当前 INT，保留重复项。可复制导出的配方对象。

完全独立的工作台可引用 `GrayplanetsDelight.dll`。晚注册配方在蓝图改写难度之前调用 `GrayplanetsDelight.CraftApi.Register(recipe)`。成功制作固体后一次调用 `GrayplanetsDelight.CraftApi.Complete(body, recipe, products)`，传入这批新物品。液体用 `GrayplanetsDelight.CraftApi.Fill(body, recipe, () => bottle.AddLiquid(id, ml))` 包住实际装瓶操作。以上操作在单机或房主游戏主线程执行，沿用原版生成流程时无需再调。

如需继承，每次配方新建一份 `CraftIngredients`，在扣料前记录实际消耗的固体和液体，省略未用到的调用。取消或失败时丢弃记录。成功后一次传入全部新成品，或用一次调用包住所有同步分装。示例的每个 portion 提供目标 WaterContainerItem 和毫升数。旧接口仍可单独使用，仅生成新词条。不要同时走两条路径。

```csharp
// using GrayplanetsDelight;
var inputs = new CraftIngredients();
foreach (Item solid in consumedSolids)
    inputs.AddSolid(solid);
inputs.AddLiquid(sourceBottleItem, consumedLiquidId, consumedMl);

// After the workstation commits the craft
if (recipe.result.isLiquid)
    CraftApi.Fill(body, recipe, () => {
        foreach (var portion in portions)
            portion.Bottle.AddLiquid(recipe.result.id, portion.Ml);
    }, inputs);
else
    CraftApi.Complete(body, recipe, products, inputs);
```

## 仓库结构

- [src/](src/) 包含插件入口、品质计算、小游戏、渲染及兼容代码。
- [Resources/Balance.json](Resources/Balance.json) 定义默认平衡参数，[Resources/Foods.json](Resources/Foods.json) 定义成品与配方规则。
- [Resources/Locales/](Resources/Locales/) 包含内置翻译。
- [Resources/Kitchen/](Resources/Kitchen/) 包含小游戏使用的 PNG 贴图。

## 许可

本项目采用 [MIT + NO CLAUDE License 1.0](LICENSE)（`LicenseRef-MITNC-1.0`）。该许可基于 MIT，排除 Anthropic 及许可证列明的相关方，属于源码可用许可。具体范围以 LICENSE 原文为准。游戏和第三方依赖各自适用其原有许可。
