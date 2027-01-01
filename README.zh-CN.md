# 灰星乐事

[English](https://github.com/zxq2001/GrayplanetsDelight#readme-ov-file) | **简体中文**

**2.3.1** · Casualties Unknown 烹饪模组 · [更新日志](CHANGELOG.md#联机兼容性) · [MITNC-1.1](LICENSE)

把食物制作变成可以亲手操作的小游戏。切菜、煎饼、揉面，或烤串。角色智力、配方难度和操作成绩共同影响成品的品质与词条。

- **17 种配方支持小游戏**。搅拌、熬煮、切配，甚至制作甜筒和冰沙，丰富的玩法等待你发掘。
- **食物与饮品品质**。制作出来的食物具有不同的品质，与角色智力、是否阅读蓝图和小游戏操作相关。
- **肢体与事故**。肢体状态会改变操作手感。事故、伤害和断肢影响可以分别配置。
- **联机与批量制作**。支持 Together 5.5.11 和 5.5.11-Coop。批量制作推荐搭配 QoL Unknown 1.1.9。
- **冰激淋机**可以把两种奶分别制成不同口味的冰激凌。用煎饼卷甜筒，或敲碎冰板做碗装冰沙。
- **锅具**。制作或购买一口锅，用来熬煮地下水、熬制脂肪和提高烹饪品质，还可以降低部分小游戏的难度。
- **进食动作**。角色吃喝时会把食物或容器举到嘴边。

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

安装前请确保游戏目录已安装 BepInEx 5 和 CUCoreLib 1.2.0 或更高版本。

1. 退出游戏，将 [GrayplanetsDelight.dll](https://github.com/zxq2001/GrayplanetsDelight/releases/download/v2.3.1/GrayplanetsDelight.dll) 放入 `BepInEx/plugins/`。升级时替换旧文件，只保留一份。
2. 启动后在 `BepInEx/LogOutput.log` 查找 `Grayplanet's Delight 2.3.1 ready`。初次启动自动创建配置。调整配置后需重启游戏。

**联机时**，房主和所有玩家请一起更新到灰星乐事 2.3.1，并统一使用同一版联机模组。全队任选 Together 5.5.11 或 5.5.11-Coop，两版不能互联。

## 语言与翻译

简体中文和英语（英语使用AI翻译）已内置。在 `BepInEx/config/zxq.cu.grayplanetsdelight.cfg` 中修改以下设置后重启游戏。

```ini
[Localization]
Language = Auto
```

- `Auto` 跟随游戏。填 `EN`、`zh-CN` 或语言包代码可以单独指定模组语言。
- 源码版的 `Auto` 会根据菜单文字和语言包名称识别维基中文等社区汉化，无需重命名文件。如果使用 GitHub 上的 2.3.1 发布包，或自动识别失败，可设置 `Language = zh-CN`。
- 自定义翻译请复制 [EN.json](Resources/Locales/EN.json)，保留 `other`、所有键名和每条文本的占位符。可调整 `{0}`、`{1}`、`{2}` 的顺序。使用纯文本，不添加富文本标签。
- 例如俄语包保存为 `BepInEx/config/CUCoreLib/Locales/RU-zxq.cu.grayplanetsdelight.json`，编码 UTF-8。语言代码应与游戏语言文件名一致。也可手动指定 `Language = RU`。你也可以联系我，让我把你翻译的文本加入到mod中。
- 可以只翻译部分条目。地区语言包优先，缺失内容尝试基础语言，再回退到英语。无效占位符或空文本会回退到英语。检查 BepInEx 日志排查语言包问题。字形取决于游戏字体。
- 已在 `Balance.json` 手动改名的品质或词条会保留自定义名称。恢复默认名称即可使用语言包。游戏本体的物品名仍由游戏决定。

## 食材品质继承

每份实际消耗的固体食材独立贡献词条。液体只取配方消耗的成分，同种液体按实际用量合并为一份。工具不参与。一次配方产出的同类成品共享结果，QoL 连续制作时逐份计算。翻锅和烫伤的低分仍影响新抽取的词条，原料正常继承。

原料和新抽词条一起按属性分组。正负两侧分别从低级开始配对。每对同名、同等级的词条有 **1/3 的概率升一级**。未升阶则保留原等级，本次不再配对。升阶后可与同级词条继续配对，每次独立判定。每侧取剩余最高级，正负相减，平级抵消，最后正面封顶Ⅳ、负面封顶Ⅲ。例如两条扎实Ⅳ遇到一条空心Ⅲ，若升阶到临时Ⅴ级则留下扎实Ⅱ，否则留下扎实Ⅰ。继承不占抽取槽，最多保留八组。不会腐坏的成品舍弃耐放和易腐。

缺少对应基础恢复量时，扎实和多汁改为每口或每 100 mL 加 0.5 / 1 / 2 / 4 点，空心和偏干扣 0.5 / 1 / 2 点。无基础增重时，营养均衡按体重偏移调整最多 ±0.1 / 0.2 / 0.3 / 0.6 点，营养不足扣 0.05 / 0.1 / 0.2 点。

**液体**按每 100 mL 的效果就近评级，零和Ⅰ级之间也取中点，相等取高档。扎实和多汁从 7.5%、22.5%、40%、75% 开始计为Ⅰ至Ⅳ级。更低的效果保留但不计分。旧液体按原浓度评级。混合后多汁 +25% 为Ⅱ级，饮用仍为 +25%，继承到有补水量的新成品时按Ⅱ级赋予 +30%。展开说明可看各成分的词条名和等级。

## 烹饪小游戏

在制作栏选中一份或一批成品，点击制作。支持液体 `soup`、`producejuice`、`refinedjuice`、固体 `pancake`、`foliagemeal`、`pemmican`、`bread`、`nutrientbar`、`burger`、`cookedanimalflesh` 和预装液体的 `bowlofcereal`。食品配置和配方黑名单仍然有效。

使用锅可以通过熬煮小游戏一次制作 **500 mL 水**或 **300 mL 脂肪**。原版的水和脂肪配方不参与品质计算。

**甜筒和冰沙**各有原味和巧克力味。用冰激淋机挤出冰激凌，或用可敲打工具把冰敲碎、碾成冰沙。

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
| EnableEatingAnimations | true | Eating 分组，在本机显示进食与饮用动作。关闭后恢复原版动作和音效时机 |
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

本项目采用 [MIT + No Capture License 1.1](LICENSE)（`LicenseRef-MITNC-1.1`）。该许可基于 MIT，属于源码可用许可。第 2 条根据相关方的 AI 训练行为及其对研究或模型访问的限制，界定哪些主体不获授权。游戏和第三方依赖各自适用其原有许可。
