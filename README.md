# Grayplanet's Delight

**English** | [简体中文](./README.zh-CN.md)

**2.2.0** · Cooking for Casualties Unknown · [Changelog](CHANGELOG.md#english) · [MITNC-1.1](LICENSE)

Slice ingredients, flip pancakes, knead dough or roast meat over a campfire. Your technique, character intelligence and recipe difficulty affect the quality and traits of the food you make.

- **13 recipes with minigames.** Soup and refined juice share a stirring minigame. Both pot recipes use heat control, and rendering fat starts with cutting meat.
- **Food and drink quality.** Quality depends on your character's Intelligence, whether you've read the blueprint, and your minigame score.
- **Limbs and accidents.** Limb condition affects how you handle tools and ingredients. Accidents, injuries and missing limb penalties have separate settings.
- **Multiplayer and batch crafting.** Supports Together 5.5.8+ and QoL Unknown 1.1.9.
- **Cooking pot.** Craft or buy a pot to boil groundwater, render fat and improve food quality. When stirring soup or refined juice, having a pot in your inventory or within pickup range lets you vary your speed and stray a little farther from the dashed circle.
- **Eating and drinking.** Your character raises food or a container to their mouth. If both hands are full, the off-hand item briefly disappears from view. Attacks can interrupt the animation. Inventory slots, consumption and stat changes stay the same.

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

### Inheriting quality from ingredients

Each consumed solid contributes once. Only the liquid components spent by the recipe count. Portions of one liquid are combined by volume before inheritance. Tools contribute nothing. Identical outputs of a single craft share a roll. QoL batches roll once per recipe execution. Accident penalties affect new rolls while ingredients pass on their usual traits.

Pool ingredients and new rolls by attribute. On each side, pair equal tiers from lowest to highest, carrying each pair up one tier. Keep the highest remaining tier on each side, subtract opposing tiers and drop ties. Cap the result at positive IV or negative III only after subtraction. Two positive IVs against a negative III therefore leave positive II. Inheritance uses none of the roll slots. Keep up to eight groups and drop decay traits on products that cannot spoil.

Without base recovery, a positive hunger or thirst trait grants 0.5 / 1 / 2 / 4 per bite or 100 mL. Negative tiers deduct 0.5 / 1 / 2. Without base weight gain, Balanced Nutrition adjusts weight by up to ±0.1 / 0.2 / 0.3 / 0.6 toward baseline. Low in nutrients deducts 0.05 / 0.1 / 0.2.

**Drinks** use the nearest tier per 100 mL, including zero, with ties rounding up in strength. Filling and Juicy start at 7.5%, 22.5%, 40% and 75%. Weaker effects still apply but score zero. Existing drinks retain their concentrations. Juicy +25% rates as II and still gives +25% when consumed. A new product inheriting tier II gets the standard +30% if it restores thirst. Expand a mixed drink to see the names and tiers of each component's traits.

## Cooking minigames

Select a single serving or a batch in the crafting menu and click Craft. Minigames cover the liquids `soup`, `producejuice` and `refinedjuice`, the solids `pancake`, `foliagemeal`, `pemmican`, `bread`, `nutrientbar`, `burger` and `cookedanimalflesh`, and the prefilled `bowlofcereal`. Food settings and recipe exclusions still apply.

Two new high-yield recipes, **Water (Pot, 500 mL)** and **Fat (Pot, 300 mL)**, require a cooking pot and feature a dedicated simmering minigame. The original filtered water and fat recipes now skip quality calculations and produce liquids with no quality grade or traits.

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
| EnableEatingAnimations | true | Under Eating. Show eating and drinking animations locally. Disable to restore the original animations and sound timing |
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

This project uses the [MIT + No Capture License 1.1](LICENSE) (`LicenseRef-MITNC-1.1`), a source-available license based on MIT. Section 2 defines which parties are excluded based on their AI training practices and restrictions on research or model access. The game and third-party dependencies retain their own licenses.
