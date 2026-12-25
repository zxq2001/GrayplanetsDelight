# Changelog · 更新日志

## [2.2.0](https://github.com/zxq2001/GrayplanetsDelight/releases/tag/v2.2.0) · 2026-12-26

[English](#english) · [简体中文](#简体中文) · [Balance tables / 数值表](#balance) · [v2.1.0 → v2.2.0](https://github.com/zxq2001/GrayplanetsDelight/compare/v2.1.0...v2.2.0)

### English

**Ingredients now pass their traits on to the finished dish.** Two ingredients with Filling II can combine into Filling III. Your cooking score affects the traits you roll alongside them. You can also make or buy a cooking pot, boil groundwater and render fat.

#### Cooking pot and two new minigames

- The reusable **Cooking Pot** holds 1,500 mL, weighs 1.5u empty and 2.5u full, fits on a belt and dispenses 100 mL per sip. It collects fluid when exposed and stops collecting when stored. Traders can sell empty pots at a base price of 20.
- Craft a pot under **Tools** at INT 8 with 3 scrap panels, 1 scrap tube, 1 wood panel and 20 mL of biochem. Requires hammering 1 and cutting 1.
- **Water (Pot, 500 mL)** requires INT 3 and a heat source of 0.5. Filter 500 mL of groundwater from another container, or boil the entire pot if it holds only groundwater and contains at least 500 mL. Accumulate **3 seconds** in the white zone.
- **Fat (Pot, 300 mL)** requires INT 10, two portions of meat at 20% condition or better, a heat source of 1 and cutting 0.5. Cut across both pieces twice, then down through both once they line up. After the pieces fall into the pot, accumulate **5 seconds** in the white zone. Cutting contributes 30% of the score and heat control contributes 70%. Cutting and the drop animation are untimed.
- Hold or tap the attack key to raise the heat and release to cool. The pointer has momentum. The white zone moves and shrinks as you progress. Higher INT makes it wider. Leaving the zone pauses progress while the clock keeps running. Faster cooking earns a higher score.
- Cutting uses the game's hand sprites. The hands withdraw for cooking. Flame size follows the heat, the water gradually clears and the heat cue appears above the pot. Both recipes use a score of 60 if minigames are disabled.
- You can top up a pot holding only the target liquid if there is room for the full batch. Existing contents mix by volume after cooking and contribute no inherited traits. Low INT can still reduce the yield or cause a failure.
- **The original 50 mL filtered water and 100 mL fat recipes skip minigames and quality calculations.** They neither roll nor inherit traits.
- A pot carried or within pickup range can improve soup, refined juice, pancakes and pemmican. A light green indicator shows the bonus, and the game checks again at completion. A serious mistake cancels the bonus. The two pot recipes include it automatically. Extra pots do not stack.
- By default the pot adds 5 percentage points to the positive chance, subject to its cap. Among positive rolls, it shifts 2 points from I to II and 4 from I to III. At scores of 95 or more, it also shifts 0.5 points from III to IV. The host controls these values and the search radius under `[CookingPot]`.

#### Inheritance, tier IV and Grayplanet's Finest

- Each consumed solid counts separately. Only the liquid components actually spent count, with portions of the same liquid combined by volume. Tools are excluded.
- For each attribute, combine ingredient traits with new rolls. Pair equal tiers on each side, starting with the lowest. Pairs can upgrade repeatedly. Keep the strongest remaining tier on each side, subtract opposing tiers and discard ties. Apply the positive IV and negative III caps last. Two positive IVs against a negative III leave positive II.
- Inherited traits take no roll slots. A product can keep all eight attribute groups. Recovery and weight traits have fixed effects on products without the corresponding base effect. Products that cannot spoil drop decay traits. An accident affects new rolls through the cooking score, while ingredients still pass on their traits.
- At scores of 95–100, each new positive roll has a **0.5%–3%** base chance of tier IV, increasing by 0.5 percentage points per score point. Inheritance can also produce tier IV. **Grayplanet's Finest** ranks above Masterpiece and requires at least 25 net points and one positive IV. Both the grade and tier IV traits appear in gold.
- Mixed drinks now receive a grade based on points. Effects per 100 mL map to the nearest tier, including zero, with ties going to the stronger tier. A drink with +25% thirst recovery displays Juicy II and still gives +25%. A new product inheriting Juicy II gets the standard +30% when it has base thirst recovery. Expand a mixture to see each component's trait names and tiers.

#### Balance and feedback

- At INT 10 or below, the first three slots start at 80%, 50% and 20%. Each additional level adds 2 percentage points to each, capped at 100%, 80% and 50%. **Slot four** starts at 10% at INT 15 and gains 5 points per level up to 60%.
- Scores below 60 now reduce both the chance and strength of positive rolls more sharply. Strong negative traits are more likely. Long-lasting and Perishable have stronger effects and revised scores. See the [tables](#balance) for exact values.
- **Balanced Nutrition** replaces Nutritious. Below the baseline it increases weight gain, and above it reduces weight gain. The effect scales linearly from zero at the baseline to a maximum adjustment of 33%, 66%, 100% or 150% at an offset of ±50. Tier IV can cause weight loss. Low in nutrients keeps its fixed penalty.
- Cuts, wrench strikes, burns and spills cause more damage. Cut droplets now match the player character's yellow blood. The nutrient bar guide explains how to hold and drag left and right, then release when the entire outline is in the light band.
- If the final craft fails after a minigame, an in-game alert identifies a missing heat source, missing ingredients or no output where possible. Multiplayer clients can receive failure alerts from the host.

#### Upgrading and compatibility

- Existing food keeps its rolls. Old Nutritious traits migrate by tier. Mixed drinks keep their concentrations and are regraded. The mod backs up and upgrades older `Balance.json` defaults, retains custom values and adds tier IV and `finestMinimum`.
- Identical outputs from one craft share the result. QoL batches share a cooking score and recheck inputs, pot capacity and quality for each craft. Together uses host settings for pot bonuses and drink protection.
- Custom workstations can pass consumed ingredients through `CraftIngredients` to new overloads of `CraftApi.Complete` and `CraftApi.Fill`. Existing calls still work. See the [integration examples](README.md#integration-with-other-mods).
- English and Simplified Chinese now cover the new recipes, grades, controls and alerts. Each README has a single-language title. The English link in the Chinese guide returns to the repository overview.
- Tested in isolated game instances with Together 5.5.9–5.5.11 and QoL Unknown 1.1.9. Live multiplayer remains unverified.

### 简体中文

**食材的词条现在可以带到下一道菜里。** 例如，两份带有扎实Ⅱ的食材可以合出扎实Ⅲ。本次新抽到的词条也会一起参与合成。你还可以自己做一口锅，或找商人买一口，用来煮水和熬脂肪。

#### 锅与两道新配方

- 新增工具**锅**，容量 1500 mL，空重 1.5u，满重 2.5u。可放入皮带，每口可喝 100 mL。暴露在外时会收集环境流体，收纳后停止收集。商人可能出售空锅，基础价格为 20。
- 智力 8 时可在工具栏制作锅。消耗废料板 ×3、废料管 ×1、木板 ×1 和生化流体 20 mL，需要可捶打 1 和可切割 1。
- **水（锅，500ml）** 需要智力 3、热源 0.5。每次从外部容器取 500 mL 地下水。若锅中只有地下水且不少于 500 mL，可直接熬煮整锅。火候在白区内累计 **3 秒**即可完成。
- **脂肪（锅，300ml）** 需要智力 10、两份耐久至少 20% 的肉、热源 1 和可切割 0.5。先横切两刀，每刀同时切穿两块肉。等肉块自动排成一列后，向下纵切一刀。碎肉下锅后，在白区内累计 **5 秒**即可完成。刀工占 30%，控火占 70%。切肉和落锅不计入熬煮用时。
- 长按或连点攻击键升温，松开降温。指针有惯性，竖条上的白区会小幅移动并逐渐缩窄。智力越高，白区越宽。离开白区时保留进度，总用时继续增加。熬煮越快，控火分越高。
- 切肉使用原版持刀手和副手，控火时收起双手。火势随温度变化，火苗保持自己的摆动节奏。煮水时水会逐渐变清。开始熬煮后只在上方提示火候。关闭小游戏时，两道锅制配方均按 60 分结算。
- 空锅和仅装有对应成品的锅都能用，续装时需要留足空间。锅里原有的液体只在成品装入后按体积混合，不参加继承。智力不足仍可能减产或失败。
- **原版 50 mL 过滤水和 100 mL 脂肪跳过小游戏和品质计算，既不抽取也不继承词条。**
- 做肉汤、精制果汁、煎饼或干肉饼时，随身或附近可拾取的锅可以提供加成。小游戏中会显示浅绿色提示，结算时再次检查。严重失误取消本次加成。两道锅制配方自带一次加成，多口锅不叠加。
- 默认正面概率增加 5 个百分点，仍受原上限约束。抽到正面词条后，从Ⅰ级概率中分别划出 2、4 个百分点给Ⅱ、Ⅲ级。操作分达到 95 分时，再从Ⅲ级划出 0.5 个百分点给Ⅳ级。联机由房主在 `[CookingPot]` 下配置加成及地面检测半径。

#### 词条继承、正面Ⅳ级与灰星珍馐

- 每份实际消耗的固体食材独立贡献词条。混合液体只取实际消耗的成分，同种液体按用量合并为一份。工具不参与。
- 食材和新抽词条按属性分组。正负两侧分别从低级开始，两条同级合成高一级，允许连续升级。每侧取剩余最高级，再按等级相减，平级抵消。最后才按正面Ⅳ级、负面Ⅲ级封顶。例如两条扎实Ⅳ先合到临时Ⅴ级，遇到空心Ⅲ，留下扎实Ⅱ。
- 继承不占抽取槽，成品最多保留八组属性。没有基础饥饿度恢复、口渴值恢复或增重效果时，对应词条改为固定数值。不会腐坏的成品舍弃耐放和易腐。严重失误的低分影响新抽词条，食材照常继承。
- 操作分达到 95～100 分时，每条新抽正面词条有 **0.5%～3%** 的基础概率直接获得Ⅳ级，每分增加 0.5 个百分点。也可以通过继承合出Ⅳ级。新增高于杰作的**灰星珍馐**，默认要求净品质分至少 25，且至少有一条正面Ⅳ级词条。灰星珍馐和Ⅳ级词条均以金色显示。
- 混合液体也按品质分评级。每 100 mL 的实际效果按最接近的等级显示，零效果也参与比较，正好处在中点时取较高等级。例如补水 +25% 显示多汁Ⅱ，喝下时仍按 +25% 生效。继承到有基础补水量的成品后，按Ⅱ级标准值 +30% 生效。展开混合液体可查看各成分的词条名和等级。

#### 平衡调整与操作反馈

- 智力 10 及以下，前三槽默认开启概率为 80%、50%、20%。此后每级各增加 2 个百分点，上限为 100%、80%、50%。智力 15 时**第四槽**以 10% 概率开启，此后每级增加 5 个百分点，最高 60%。
- 加重 60 分以下的操作惩罚。低分时更难获得正面及高等级正面词条，更容易出现高等级负面词条。耐放和易腐的效果增强，品质分重新调整。详见[数值表](#balance)。
- **营养丰富改为营养均衡**。按进食时的体重偏移线性调整增重量，低于 0 多增重，高于 0 少增重。偏移为 0 时无修正，在 ±50 时达到满幅。Ⅰ至Ⅳ级最多分别调整 33%、66%、100%、150%，Ⅳ级可使超重角色减重。营养不足仍按固定比例减少增重量。
- 提高割伤、扳手砸伤、烫伤及翻锅的受伤数值。割伤改用与原版角色一致的黄色血滴。营养棒第二阶段会明确提示长按、沿中线左右拖动，并在整个轮廓进入亮带后松开。
- 小游戏结束后若制作失败，游戏会在屏幕下方弹出提示。可识别热源失效、材料不足或超出范围、未产出食物等情况。联机客户端也能收到房主端的失败提示。

#### 升级与兼容

- 已有食物不重抽。旧版营养丰富按等级转为营养均衡，混合饮品保留原浓度并自动重新评级。升级旧版 `Balance.json` 时备份原文件，迁移旧默认值，保留自定义数值，补齐Ⅳ级数据及 `finestMinimum` 门槛。
- 单次配方产出的同类成品共享品质。QoL 批量制作共享操作分，每份独立检查食材和锅容量并结算品质。Together 联机时，锅具加成和高品质饮品保护采用房主设置。
- 第三方工作台可用 `CraftIngredients` 记录实际消耗的食材，传给 `CraftApi.Complete` 或 `CraftApi.Fill` 的新重载。原有调用方式继续可用，详见[开发接入示例](README.zh-CN.md#其他模组如何接入)。
- 补齐新配方、品质、操作和提示的中英文本。中英文 README 各自仅保留本语言标题，中文页的 English 链接返回仓库首页的 README 区域。
- 已在隔离游戏环境测试 Together 5.5.9～5.5.11 和 QoL Unknown 1.1.9。尚未进行真人联机验证。

### Balance

#### 数值表 · v2.1.0 → v2.2.0

All figures use the default configuration. Arrows compare the previous release with this one.

以下均为默认配置，箭头左侧为上一正式版，右侧为本次更新。

**Tier IV traits · 正面Ⅳ级词条**

| Trait / 词条 | Effect / 效果 | Points / 分数 |
|---|---|---:|
| Filling / 扎实 | Hunger recovery / 饥饿度恢复 +100% | 15 |
| Juicy / 多汁 | Thirst recovery / 口渴值恢复 +100% | 15 |
| Long-lasting / 耐放 | Decay rate / 腐坏速率 −90% | 8 |
| Delicious / 美味 | Mood / 情绪值 +6 | 10 |
| Energizing / 提神 | Energy / 精力 +12 | 10 |
| Warming / 暖胃 | Core temperature / 核心体温 +1°C (max / 上限 37°C) | 6 |
| Balanced Nutrition / 营养均衡 | Weight gain / 增重量 (max / 上限 ±150%) | 6 |
| Easy to digest / 易消化 | Sickness / 反胃程度 −8 | 8 |

**Inherited traits without a matching base effect · 缺少基础效果时的继承数值**

Values apply per bite or per 100 mL. Balanced Nutrition scales with the eater's weight offset.

下表按每口或每 100 mL 计。营养均衡仍按进食者的体重偏移调整。

| Trait / 词条 | I | II | III | IV |
|---|---:|---:|---:|---:|
| Filling or Juicy / 扎实或多汁 | +0.5 | +1 | +2 | +4 |
| Unsatisfying or Dry / 空心或偏干 | −0.5 | −1 | −2 | — |
| Balanced Nutrition (max) / 营养均衡上限 | ±0.1 | ±0.2 | ±0.3 | ±0.6 |
| Low in nutrients / 营养不足 | −0.05 | −0.1 | −0.2 | — |

**Decay rate and points · 腐坏速率与品质分**

| Trait / 词条 | I | II | III |
|---|---:|---:|---:|
| Long-lasting / 耐放 | −25% → −30% | −40% → −50% | −60% → −70% |
| Perishable / 易腐 | +25% → +50% | +50% → +100% | +100% → +200% |
| Points / 品质分 | ±2 → ±1 | ±4 → ±2 | ±7 → ±4 |

**Low cooking scores · 低操作分惩罚**

The chance adjustment uses percentage points. Each tier column shows the new distribution after the sign is rolled, before pot bonuses. Values between rows interpolate linearly.

正面概率修正以百分点计。等级列为新版判定正负后、应用锅具加成前的分布。相邻档位间线性插值。

| Score / 操作分 | Positive chance / 正面概率修正 | Positive / 正面 I · II · III | Negative / 负面 I · II · III |
|---:|---:|---:|---:|
| 0 | −15 → −40 | 84% / 15% / 1% | 10% / 20% / 70% |
| 20 | −10 → −25 | 70% / 24% / 6% | 20% / 35% / 45% |
| 40 | −5 → −10 | 55% / 33% / 12% | 30% / 40% / 30% |
| 60 | 0 → 0 | 45% / 35% / 20% | 45% / 35% / 20% |

**Injury per affected limb · 单次事故对受伤部位的影响**

| Accident / 事故 | Skin damage / 皮肤损伤 | Muscle damage / 肌肉损伤 | Bleeding / 流血 | Pain / 疼痛 |
|---|---:|---:|---:|---:|
| Cut / 割伤 | 10 → 18 | 0 → 2 | 1.5 → 3 | 8 → 16 |
| Deep cut / 深割伤 | 18 → 32 | 0 → 8 | 3 → 6 | 15 → 30 |
| Wrench strike / 扳手砸伤 | 3 → 6 | 5 → 14 | 0 | 12 → 22 |
| Heavy wrench strike / 扳手重砸 | 5 → 12 | 10 → 28 | 0 | 20 → 38 |
| Pancake burn / 煎饼烫伤 | 8 → 15 | 1 → 2 | 0 | 10 → 20 |
| Pemmican oil burn / 干肉饼油烫伤 | 10 → 22 | 2 → 4 | 0 | 12 → 26 |
| Campfire burn / 篝火烫伤 | 12 → 28 | 3 → 7 | 0 | 15 → 35 |
| Soup spill / 肉汤翻锅 | 14 → 30 | 3 → 6 | 0 | 15 → 32 |
| Refined juice spill / 精制果汁翻锅 | 12 → 24 | 2 → 4 | 0 | 12 → 27 |
