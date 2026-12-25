# Grayplanet's Delight

**English** | [简体中文](./README.zh-CN.md)

**2.2.0** · Cooking for Casualties Unknown · [Changelog](CHANGELOG.md#english) · [MITNC-1.0](LICENSE)

Slice ingredients, flip pancakes, knead dough or roast meat over a campfire. Your technique, character intelligence and recipe difficulty affect the quality and traits of the food you make.

- **13 recipes with minigames.** Soup and refined juice share a stirring minigame. Both pot recipes use heat control, and rendering fat starts with cutting meat.
- **Food and drink quality.** Items keep their original IDs. Traits persist in saves and carry over when you mix drinks.
- **Limbs and accidents.** Limb condition affects how you handle tools and ingredients. Accidents, injuries and missing limb penalties have separate settings.
- **Multiplayer and batch crafting.** Tested in isolation with Together 5.5.9–5.5.11 and QoL Unknown 1.1.9.
- **Cooking pot.** Craft or buy a pot to filter groundwater, render fat and improve cooking quality.

## Building from source

The project targets `netstandard2.1` and has been tested with .NET SDK 10.0.402. Game and third-party DLLs are excluded from the repository. Install BepInEx 5, CUCoreLib 1.2.1 and Together 5.5.9–5.5.11 in the game directory before building. Together provides compile-time references and is optional for single-player use. You can build without QoL Unknown.

Open PowerShell in the repository root and replace the example path with the folder containing `CasualtiesUnknown.exe`.

```powershell
$game = 'C:\Games\Casualties Unknown'
dotnet build -c Release "-p:GameDir=$game"
```

Alternatively, set `CASUALTIESTOGETHER_GAME_PATH` and run `dotnet build -c Release`. If assemblies are missing, check the paths in the [project file](GrayplanetsDelight.csproj).

| Directory | Required files |
| --- | --- |
| `CasualtiesUnknown_Data/Managed/` | Game, Unity, TextMeshPro and Newtonsoft.Json assemblies |
| `BepInEx/core/` | `BepInEx.dll`、`0Harmony.dll` |
| `BepInEx/plugins/` | `CUCoreLib.dll` |
| `BepInEx/plugins/Together/` | `CasualtiesMP.dll`、`LiteEntitySystem.dll`、`LiteNetLib.dll` |

The build produces `bin/Release/netstandard2.1/GrayplanetsDelight.dll`. The DLL includes the default configuration and kitchen textures. You can leave the `Resources/` folder in the repository.

## Installation and use

Install BepInEx 5 and CUCoreLib 1.2.0 or later in the game directory.

1. Close the game. Place `GrayplanetsDelight.dll` in `BepInEx/plugins/`. Remove duplicate copies when upgrading. The host and all clients should use the same version.
2. Start the game and look for `Grayplanet's Delight 2.2.0 ready` in `BepInEx/LogOutput.log`. The first launch creates the configuration files. Restart after changing settings.

## Cooking pot and recipes

The cooking pot (`gpd_cookingpot`) fits on a belt. It holds 1,500 mL, weighs 1.5u empty or 2.5u full and dispenses 100 mL per sip. It collects ambient fluids when exposed. Storing it in a bag or belt stops collection. Traders may stock empty pots at a base price of 20. Pots do not spawn as natural loot.

| Recipe | INT | Consumed | Tools |
|---|---:|---|---|
| Cooking Pot (Tools) | 8 | 3 scrap panels, 1 scrap tube, 1 wood panel, 20 mL biochem | Hammering 1, cutting 1 |
| Water (Pot, 500 mL) | 3 | 500 mL groundwater from another container or all groundwater in the pot | Pot, heat source 0.5 |
| Fat (Pot, 300 mL) | 10 | 2 portions of meat with at least 20% condition each | Pot, heat source 1, cutting 0.5 |

**Filling and refilling.** A pot holding only 500–1,500 mL of groundwater filters its entire contents. For example, collecting 600 mL normally yields 600 mL of filtered water. Filtering from another container uses 500 mL per craft. Use an empty pot or one holding up to 1,000 mL of filtered water. Rendering produces 300 mL of fat in an empty pot or one holding up to 1,200 mL of fat. Mixed contents disqualify a target pot. Low INT can still reduce yield or cause failure.

Filtering in place takes priority. Otherwise, matching contents take priority over empty pots, with ties decided by ingredient search order. With `ProtectHighQualityDrinks` enabled, empty pots take priority over drinks graded Excellent or higher. The pot stays in place. Batch crafting checks capacity on every step. Existing contents only mix by volume after production and never contribute inherited traits.

**Quality** for both pot recipes depends on your cooking score. Disabling minigames sets the score to 60. Rendered fat inherits traits from both portions of meat. The original 50 mL filtered water and 100 mL fat recipes skip minigames and quality calculations entirely. They neither roll nor inherit traits. Existing liquids keep their effects.

**Pot bonus.** Soup, refined juice, pancakes and pemmican benefit from a pot in your inventory or within pickup reach on the ground. The pot may contain any liquid. A green indicator appears in the minigame. The game checks again at settlement. A serious accident cancels the bonus. Both pot recipes receive the bonus automatically. Extra pots do not stack. Inherited traits and negative tier odds stay unchanged.

The host controls `[CookingPot]`. Use the same DLL build on all peers. Probabilities below are percentage points. The original positive chance caps still apply. Tiers II and III draw from I, and tier IV draws from III.

| Setting | Default | Effect |
|---|---:|---|
| EnablePotBonus | true | Enable pot bonuses |
| PotPositiveBonus | 5 | Positive trait chance |
| PotTier2Bonus | 2 | Positive tier II chance |
| PotTier3Bonus | 4 | Positive tier III chance |
| PotTier4Bonus | 0.5 | Positive tier IV chance at scores of 95 or higher |
| PotDetectionRadius | 10 | Ground search radius, capped at 10. Set to 0 for carried pots only |

## Language and translations

Simplified Chinese and English are built in. The English translation was generated with AI. Edit the following setting in `BepInEx/config/zxq.cu.grayplanetsdelight.cfg` and restart the game.

```ini
[Localization]
Language = Auto
```

- `Auto` follows the game language. Enter `EN`, `zh-CN` or a language pack code to override the language for this mod.
- Copy [EN.json](Resources/Locales/EN.json) to start a translation. Keep the `other` object, all keys and each entry's placeholders. You can reorder `{0}`, `{1}` and `{2}` to fit your language. Use plain text without rich text tags.
- For example, save a Russian pack as `BepInEx/config/CUCoreLib/Locales/RU-zxq.cu.grayplanetsdelight.json` in UTF-8. Match the code to the game's language filename or set `Language = RU` manually. You can also contact me to have your translation included in the mod.
- Partial translations work. Regional packs take priority, followed by the base language and then English. Empty entries and invalid placeholders fall back to English. Check the BepInEx log for errors. Character support depends on the game's fonts.
- Custom grade and trait names in `Balance.json` take priority. Restore the default names to use translations. The game controls its own item names.

### Ingredient inheritance and Grayplanet's Finest

Each consumed solid contributes once. Only the liquid components spent by the recipe count. Portions of one liquid are combined by volume before inheritance. Tools contribute nothing. Identical outputs of a single craft share a roll. QoL batches roll once per recipe execution. Accident penalties affect new rolls while ingredients pass on their usual traits.

Pool ingredients and new rolls by attribute. On each side, pair equal tiers from lowest to highest, carrying each pair up one tier. Keep the highest remaining tier on each side, subtract opposing tiers and drop ties. Cap the result at positive IV or negative III only after subtraction. Two positive IVs against a negative III therefore leave positive II. Inheritance uses none of the roll slots. Keep up to eight groups and drop decay traits on products that cannot spoil.

**Grayplanet's Finest** requires at least 25 net points and a positive tier IV. Both the grade and tier IV traits appear in gold. At cooking scores 95–100, each new positive trait shifts 0.5 to 3 percentage points from tier III to IV in steps of 0.5 per score point.

| Trait | Tier IV effect | Points |
|---|---|---:|
| Filling / Juicy | +100% hunger / thirst recovery | 15 |
| Long-lasting | −90% decay rate | 8 |
| Delicious / Energizing | +6 mood / +12 energy | 10 |
| Warming | +1°C up to 37°C | 6 |
| Balanced Nutrition | Up to ±150% weight gain, allowing weight loss | 6 |
| Easy to digest | −8 sickness | 8 |

Without base recovery, a positive hunger or thirst trait grants 0.5 / 1 / 2 / 4 per bite or 100 mL. Negative tiers deduct 0.5 / 1 / 2. Without base weight gain, Balanced Nutrition adjusts weight by up to ±0.1 / 0.2 / 0.3 / 0.6 toward baseline. Low in nutrients deducts 0.05 / 0.1 / 0.2.

**Drinks** use the nearest tier per 100 mL, including zero, with ties rounding up in strength. Filling and Juicy start at 7.5%, 22.5%, 40% and 75%. Weaker effects still apply but score zero. Existing drinks retain their concentrations. Juicy +25% rates as II and still gives +25% when consumed. A new product inheriting tier II gets the standard +30% if it restores thirst. Expand a mixed drink to see the names and tiers of each component's traits.

### Cooking scores and trait tiers

Before the tier IV adjustment, each trait first rolls as positive or negative, then rolls for tier I, II or III using the corresponding column. Intermediate scores use linear interpolation. At 90 points, a positive trait has a 35% chance of tier III and a negative trait has a 7.5% chance. The score still affects strength after the positive chance reaches its cap.

At INT 10 or below, the first three slots roll independently at 80%, 50% and 20%. Each additional INT adds 2 percentage points, up to 100%, 80% and 50%. A fourth slot starts at 10% at INT 15 and gains 5 percentage points per level up to 60%. Each group can appear only once. All slots can roll negative traits.

Balanced Nutrition adjusts weight gain at consumption. Below the baseline it increases weight gain, and above it reduces weight gain. The adjustment scales linearly from zero at the baseline to a maximum of 33% / 66% / 100% for tiers I / II / III at a weight offset of ±50. Low in nutrients still reduces weight gain by a fixed percentage. Existing Nutritious traits convert at the same tier. Mixed drinks keep their stored concentrations.

Slow and fast decay traits change the decay rate by −30% / −50% / −70% and +50% / +100% / +200%, respectively. They contribute ±1 / ±2 / ±4 quality points.

| Score | Positive I / II / III | Negative I / II / III | Positive chance change (percentage points) |
|---:|---|---|---:|
| 0 | 84% / 15% / 1% | 10% / 20% / 70% | −40 |
| 20 | 70% / 24% / 6% | 20% / 35% / 45% | −25 |
| 40 | 55% / 33% / 12% | 30% / 40% / 30% | −10 |
| 60 | 45% / 35% / 20% | 45% / 35% / 20% | 0 |
| 80 | 35% / 35% / 30% | 55% / 35% / 10% | +5 |
| 100 | 25% / 35% / 40% | 65% / 30% / 5% | +10 |

These are the default values. The 60-point row uses `tierWeights` from `Balance.json` and also applies to recipes without a minigame. Existing food keeps its original rolls.

Fixed effects apply per bite or in proportion to the volume you drink. When you mix the same liquid, effects are weighted by the volume added. Plain liquid dilutes traits and opposite effects cancel out. Different liquids retain separate records. Fixed effects are summed across the sip before stat limits apply.

For example, 50 mL of Energizing I water grants 1 Energy. Add 50 mL of plain water and the entire bottle still grants 1 Energy. Mixed drinks show net effects by default, wrapping to fit the tooltip with up to three entries per line. Warming raises core temperature up to 37°C. Character traits and stat limits may change the actual benefit.

## Cooking minigames

Select a single serving or a batch in the crafting menu and click Craft. Minigames cover both pot recipes, the liquids `soup`, `producejuice` and `refinedjuice`, the solids `pancake`, `foliagemeal`, `pemmican`, `bread`, `nutrientbar`, `burger` and `cookedanimalflesh`, and the prefilled `bowlofcereal`. Food settings and recipe exclusions still apply.

- **Water (Pot, 500 mL)** — Hold or tap the attack key to raise the heat and release to cool. Keep the pointer in the white zone on the vertical bar for a total of **3 seconds**. Leaving the zone pauses progress. Higher Intelligence widens the zone. It drifts slowly and narrows as you cook. Shorter cooking times earn higher scores.
- **Fat (Pot, 300 mL)** — Drag from the circle to the right twice, cutting through both pieces each time. Once they line up vertically, cut down through both. Press again after the pieces land in the pot and accumulate **5 seconds** in the white zone. Cutting counts for 30% and heat control for 70%. The timer excludes cutting and the drop into the pot.

Use the attack key (left mouse button by default). The minigames show your character's paws. Stirring follows your dominant hand, while the pancake spatula stays in the lower right. Press Esc or the item interaction key to cancel. Losing focus or consciousness also interrupts cooking. Interruptions preserve ingredients. The game rechecks ingredients and crafts the item only after completion.

## Configuration

Settings are stored in `BepInEx/config/zxq.cu.grayplanetsdelight.cfg`.

| Setting | Default | Effect |
|---|---|---|
| Enabled | true | Master switch for CookingAccidents. When disabled, minigames and scoring still work |
| EnableInjuries | true | Disable accident damage while keeping animations, cancellations, low scores and yield penalties |
| EnableCuts | true | Knife accidents when making pemmican |
| EnableBurns | true | Pan and campfire burns, including scalds from spilled pots |
| EnableBluntInjuries | true | Wrench injuries when making produce juice |
| EnablePotSpill | true | Pot impacts and spills, independent of burns |
| EnableDoughTear | true | Dough tears |
| DamageMultiplier | 1 | Skin damage, muscle damage and pain scale, 0–5 |
| BleedingMultiplier | 1 | Bleeding from cuts, 0–5 |
| AccidentSensitivity | 1 | Higher values increase off-hand contact, heat buildup, spills and tears. Range 0.25–2. Pancakes and pemmican still burn at full heat |
| SpillLossMin / SpillLossMax | 0.3 / 0.7 | Fraction lost, 0–1. Reversed bounds are swapped automatically |
| EnableLimbVisuals | true | Show the game's missing limb sprites under CookingLimbSystem |
| EnableLimbPenalties | true | Apply missing limb penalties. When disabled, the one-handed bar layout remains |
| LimbPenaltyMultiplier | 1 | Movement penalty scale, 0–2. Zero disables the penalty |
| CookingMinigames | true | Disable to skip minigames while retaining food quality |
| ProtectHighQualityDrinks | false | During automatic filling, separate drinks graded Excellent or higher from drinks with different effects. Manual mixing is unchanged. Transfer liquid from temporary bottles within about 300 seconds. Mixed drinks are graded too |
| InferLegacyBlueprints | true | For older saves without mod data, treat a zero requirement on a previously difficult recipe as learned. Disable if other mods also clear requirements |
| ExportRecipes | false | Export Recipes.export.json on world entry to help configure exclusions |
| LogCrafts | false | Log crafting probabilities, quality scores and save diagnostics |

In `BepInEx/config/GrayplanetsDelight/`, `Balance.json` controls probabilities, traits, scores and grades. `Foods.json` defines eligible products, sip sizes and recipe exclusions. The old `previewLimit`, `reservePenaltySlot` and `showAllOnExpand` settings are inactive. Changes affect future rolls only. Keep units, grade thresholds and trait definitions consistent across players.

### Integration with other mods

Place a UTF-8 file such as `example.food.json` in the same folder. Files load in filename order, with later definitions taking priority. Registered products work automatically with standard and Together recipes. Custom workstations that bypass these functions need an integration.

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

- `effects` describes the base properties. Taste and temperature are automatic. Hunger also enables energy and digestion. Use `groups` to specify eligible traits directly. The eight groups are hunger, hydration, decay, taste, energy, temperature, nutrition and digestion. Liquids cannot roll decay. Solids must already decay to qualify. Use `{"enabled": false}` to disable an entry.
- `hunger100` and `water100` supply positive recovery values per 100 mL for previews. The game applies multipliers through its Eat and Drink callbacks. Scripts that directly change stats bypass these multipliers.
- `recipeBlacklist` matches the product and full ingredient list, including duplicates. Ingredient order and current INT are ignored. You can copy exported recipe objects.

For independent workstations, call `GrayplanetsDelight.CraftApi.Register(recipe)` before blueprint changes. Use `CraftApi.Complete(body, recipe, products)` after crafting solids or `CraftApi.Fill(body, recipe, () => bottle.AddLiquid(id, ml))` around a liquid fill. Call these on the main thread in single-player or on the host. The normal game flow already handles this.

For inheritance, create one `CraftIngredients` per craft. Record consumed solids and actual liquid portions **before** deduction. Omit unused calls. Discard inputs on cancellation or failure. On success, pass the new items together or wrap all synchronous pours in one call. In this example each portion supplies a destination WaterContainerItem and volume in mL. The old overloads still roll fresh traits without inheritance. Do not call both paths.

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

## Repository layout

- [src/](src/) contains the plugin entry point, quality calculations, minigames, rendering and compatibility code.
- [Resources/Balance.json](Resources/Balance.json) defines the default balance. [Resources/Foods.json](Resources/Foods.json) defines products and recipe rules.
- [Resources/Locales/](Resources/Locales/) contains the built-in translations.
- [Resources/Kitchen/](Resources/Kitchen/) contains the PNG textures used in minigames.

## License

[MIT + NO CLAUDE License 1.0](LICENSE) (`LicenseRef-MITNC-1.0`) is a source-available license based on MIT. It excludes Anthropic and the other parties defined in the license. See LICENSE for the full terms. The game and third-party dependencies retain their own licenses.
