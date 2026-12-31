using System;
using System.Collections.Generic;
using CUCoreLib.Data;
using CUCoreLib.Registries;
using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

[HarmonyPatch]
internal static class Desserts
{
    internal const string Machine="gpd_freezer", Cone="gpd_cone", DarkCone="gpd_cocoacone",
        Bowl="gpd_snowbowl", DarkBowl="gpd_cocoabowl", Snow="gpd_snow", DarkSnow="gpd_cocoasnow",
        Ice="icecream", Cocoa="gpd_cocoaice", Milk="milk", Chocolate="chocolatemilk";
    internal static bool IsCone(string id)=>id is Cone or DarkCone;
    internal static bool IsBowl(string id)=>id is Bowl or DarkBowl;
    internal static bool Product(string id)=>IsCone(id)||IsBowl(id);
    internal static bool Dark(string id)=>id is DarkCone or DarkBowl or DarkSnow or Cocoa;
    internal static string Cream(string id)=>Dark(id)?Cocoa:Ice;
    internal static string Slush(string id)=>Dark(id)?DarkSnow:Snow;
    internal static readonly string[] Names={Snow,DarkSnow,Cocoa,Machine,Cone,DarkCone,Bowl,DarkBowl};

    internal const DropPool TreatPools=DropPool.FoodCrate|DropPool.DropCapsule|DropPool.CapsuleContainer|DropPool.AllTraders;
    const DropPool MakerPools=DropPool.AllTraders|DropPool.DropCapsule|DropPool.ContainerCrate;

    // A fractional frequency rolls the entire entry in or out for this world.
    // Give each pair ONE ordinary entry and roll the flavor only when drawn.
    static void PickFlavor(DropPool __0,bool __result,ref string __2)
    {
        if(!__result||(__0&TreatPools)==0||(__2!=Cone&&__2!=Bowl))return;
        if(UnityEngine.Random.Range(0,2)==1)__2=__2==Cone?DarkCone:DarkBowl;
    }

    internal static void Register()
    {
        DessertIcons.Init();
        // CUCoreLib uses this same selector for inventory, pickups and drops.
        var icons=AccessTools.Method("CUCoreLib.Patches.ItemRegistryPatches:GetInventorySprite");
        if(icons!=null)Plugin.H.Patch(icons,postfix:Plugin.Hook(typeof(Desserts),nameof(SelectIcon)));
        var picker=AccessTools.Method("CUCoreLib.Registries.DropPoolRegistry:TryGetRandomItemId");
        if(picker!=null)Plugin.H.Patch(picker,postfix:Plugin.Hook(typeof(Desserts),nameof(PickFlavor)));
        using(LocaleRegistry.BeginOwnerRegistration(Plugin.Id))
        using(LiquidRegistry.BeginOwnerRegistration(Plugin.Id))
        using(ItemRegistry.BeginOwnerRegistration(Plugin.Id)){
            foreach(var id in Names){
                if(id is Snow or DarkSnow or Cocoa){
                    bool ice=id==Cocoa;
                    LiquidRegistry.Register(id,new CustomLiquidInfo{
                        name=L.T(id),description=L.T(id+"dsc"),unobtainable=!ice,nondescriptDangerous=false,
                        color=ice?new Color32(198,134,101,255):Dark(id)?new Color32(185,141,100,255):new Color32(241,255,217,255),
                        valuePerLiter=ice?26:17,qualities=new List<CraftingQuality>{new("water",ice?.5f: .8f)},
                        onDrink=(ml,b)=>Serve(b,id,ml/(ice?100:300))
                    });
                    continue;
                }
                LocaleRegistry.Register("item",id,L.T(id));
                LocaleRegistry.Register("item",id+"dsc",L.T(id+"dsc"));
                bool machine=id==Machine,bowl=IsBowl(id);
                var def=new CustomItemInfo{
                    fullName=L.T(id),description=L.T(id+"dsc"),Icon=DessertIcons.Icon(id),
                    category=machine?"tool":bowl?"custom":"food",tags=machine?"tool,belttool,cangetwet":"cangetwet",
                    weight=machine?1.5f:bowl?.5f:.2f,value=machine?25:bowl?5:6,
                    scaleWeightWithCondition=!machine,destroyAtZeroCondition=!machine,
                    decayMinutes=IsCone(id)?40:0,
                    combineable=bowl,autoFill=false,usable=true,rec=new Recognition(0),
                    DropPool=machine?MakerPools:TreatPools,MetamorphicDrop=false,
                    SpawnFrequency=picker!=null&&Dark(id)?0:1,
                    useAction=Use
                };
                if(machine)def.Battery=new BatteryProperties{Preset=BatteryItem.BatteryPreset.Medium,SpawnWithBattery=false};
                if(bowl){
                    def.capacity=300;def.slotRotation=-45;def.scaleConditionToward=.05f;
                    def.defaultContents=new(){new LiquidStack(Slush(id),300)};
                    def.LiquidMask=DessertIcons.Find("gpd_bowlfill");
                }
                ItemRegistry.Register(id,def);
            }
        }
        using(RecipeRegistry.BeginOwnerRegistration(Plugin.Id)){
            RecipeItem Part(string id,float min=0)=>new(min){specific=true,specificId=id};
            RecipeItem Tool(string id,float n)=>new(0){quality=new CraftingQuality(id,n),destroyItem=false};
            RecipeRegistry.Register(new Recipe{INT=11,category=Recipes.RecipeCategory.Tools,
                result=new RecipeResult{id=Machine,resultCondition=0},items=new(){
                    Part("icepack"),Part("scrappanel"),Part("scrappanel"),Part("scraptube"),
                    Part("plasticchunk"),Part("bundleofwires"),Part("circuitboard",.9f),Tool("hammering",1),Tool("cutting",1)
                }});
            foreach(var id in new[]{Cone,DarkCone,Bowl,DarkBowl}){
                // Register the existing save signature. ConfigureRecipe applies
                // the live requirements as soon as CUCoreLib injects the copy.
                var r=new Recipe{INT=IsBowl(id)?2:5,category=Recipes.RecipeCategory.Food,
                    result=new RecipeResult{id=id,dontDrainResultLiquid=IsBowl(id)},
                    items=new(){new RecipeItem(0){specific=true,specificId=Machine,destroyItem=false},
                        new RecipeItem(100){isLiquid=true,specific=true,specificId=Cream(id)}}};
                if(IsCone(id))r.items.Add(Part("pancake"));
                else{r.items.Add(new RecipeItem(200){isLiquid=true,specific=true,specificId="water"});r.items.Add(Tool("hammering",.1f));}
                RecipeRegistry.Register(r);
            }
        }
    }

    internal static float ChargeCost(string id)=>IsCone(id)?2:4;
    internal static bool IsRecipe(Recipe r)
    {
        // Another mod can provide an alternate recipe for the same product.
        // Only the four registered ingredient layouts use our custom settlement.
        string id=r?.result?.id;
        if(!Product(id)||r.result.isLiquid||r.isRepair||r.items?.Count!=(IsCone(id)?3:4))return false;
        var a=r.items;
        return a[0]?.specificId==Machine&&a[0].specific&&!a[0].isLiquid&&!a[0].destroyItem&&
            (a[0].minimumCondition==0||Mathf.Approximately(a[0].minimumCondition,ChargeCost(id)/100f))&&
            a[1]?.specificId==Cream(id)&&a[1].specific&&a[1].isLiquid&&a[1].minimumCondition==100&&
            (IsCone(id)?a[2]?.specificId=="pancake"&&a[2].specific&&!a[2].isLiquid&&a[2].minimumCondition==0:
                a[2]?.specificId=="water"&&a[2].specific&&a[2].isLiquid&&a[2].minimumCondition==200&&
                a[3]?.quality?.id=="hammering"&&!a[3].destroyItem&&a[3].quality.amount is .1f or .2f);
    }
    internal static void ConfigureRecipe(Recipe r)
    {
        if(!IsRecipe(r))return;
        RecipeIdentity.Preserve(r);
        r.items[0].minimumCondition=ChargeCost(r.result.id)/100f;
        if(IsBowl(r.result.id))r.items[3].quality=new CraftingQuality("hammering",.2f);
    }

    // A new machine has no battery. Leave the zero condition (and saved
    // blueprint key) intact, but do not label the crafted tool as broken.
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.simpleName),MethodType.Getter),HarmonyPostfix]
    static void SimpleName(Recipe __instance,ref string __result)=>RecipeName(__instance,ref __result);
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.fullName),MethodType.Getter),HarmonyPostfix]
    static void RecipeName(Recipe __instance,ref string __result)
    {
        if(__instance.result?.id==Machine && __result!=null)__result=__result.Replace(" (0%)","");
    }
    [HarmonyPatch(typeof(PlayerCamera),nameof(PlayerCamera.RefreshCurrentlySelectedRecipe)),HarmonyPostfix]
    static void RecipeInfo(PlayerCamera __instance)
    {
        int n=__instance.selectedRecipe;
        if(n<0 || n>=Recipes.recipes.Count || Recipes.recipes[n].result?.id!=Machine)return;
        var info=__instance.craftingPanel.transform.GetChild(10).GetComponent<TMPro.TextMeshProUGUI>();
        string line=Locale.GetOther("craftinfocondition")+"0%\n";
        if(info && info.text.StartsWith(line,StringComparison.Ordinal))info.text=info.text.Substring(line.Length);
    }

    [HarmonyPatch(typeof(Recipe),nameof(Recipe.resultSprite),MethodType.Getter),HarmonyPostfix]
    static void RecipeIcon(Recipe __instance,ref (Sprite,Color) __result)
    {
        if(IsBowl(__instance.result?.id))__result=(DessertIcons.Find(__instance.result.id+"_full"),Color.white);
    }

    static void SelectIcon(Item __0,ref Sprite __result)
    {
        if(__0&&Product(__0.id))__result=DessertIcons.Current(__0)??__result;
    }

    [HarmonyPatch(typeof(InvButton),nameof(InvButton.UpdateGraphic)),HarmonyPostfix,HarmonyPriority(Priority.Last),HarmonyAfter("net.cucorelib")]
    static void Inventory(InvButton __instance)
    {
        if(!__instance.itemImg||!__instance.itemImg.enabled)return;
        var item=__instance.GetItem();
        if(!item||!Product(item.id))return;
        var icon=DessertIcons.Current(item);
        if(icon)__instance.itemImg.sprite=icon;
        if(__instance.waterFill && IsBowl(item.id) && icon && icon.name!=item.id)
            __instance.waterFill.enabled=false;
    }
    [HarmonyPatch(typeof(Item),nameof(Item.SetCondition)),HarmonyPostfix]
    static void RefreshPortion(Item __instance)=>DessertIcons.UpdateCone(__instance);

    [HarmonyPatch(typeof(Item),nameof(Item.HandleDecay)),HarmonyPostfix]
    static void Decay(Item __instance)=>DessertIcons.UpdateCone(__instance);

    [HarmonyPatch(typeof(WaterContainerItem),nameof(WaterContainerItem.UpdateCondition)),HarmonyPostfix]
    static void RefreshBowl(WaterContainerItem __instance,Item ___item)=>DessertIcons.Bowl(___item,__instance);

    [HarmonyPatch(typeof(WaterContainerItem),"OnWillRenderObject"),HarmonyPostfix]
    static void Level(WaterContainerItem __instance,Item ___item,Material ___fillMaterial)
    {
        if(___item && IsBowl(___item.id) && ___fillMaterial)
            ___fillMaterial.SetFloat("_FillAmount",DessertIcons.Pure(__instance)?0:DessertIcons.Fill(___item.id,__instance.CurrentTotal/300));
    }

    internal static void RefreshLabels()
    {
        if(Item.GlobalItems==null)return;
        foreach(var id in Names)if(Item.GlobalItems.TryGetValue(id,out var item)){
            item.fullName=L.T(id);item.description=L.T(id+"dsc");
        }
    }
    [HarmonyPatch(typeof(Locale),nameof(Locale.GetItem)),HarmonyPrefix]
    static bool Label(string __0,ref string __result)
    {
        if(__0==null||!__0.StartsWith("gpd_",StringComparison.Ordinal))return true;
        foreach(var id in Names)if(__0==id||__0==id+"dsc"){__result=L.T(__0);return false;}
        return true;
    }
    [HarmonyPatch(typeof(Locale),nameof(Locale.GetOther)),HarmonyPrefix]
    static bool LiquidLabel(string __0,ref string __result)=>Label(__0,ref __result);
    static void Use(Body body,Item item)
    {
        if(item.id==Machine){Freezer.Use(body,item);return;}
        if(IsBowl(item.id)){item.GetComponent<WaterContainerItem>().Drink(body,100);return;}
        float amount=Mathf.Clamp(item.condition,0,.5f);
        if(amount<=0)return;
        Serve(body,item.id,amount);
        item.condition=Mathf.Max(0,item.condition-amount);
        DessertIcons.UpdateCone(item);
        Sound.Play("eatCrunch",body.transform.position);
    }

    // Cooling time is accrued per eater, including fractional sips and mixed drinks.
    internal static readonly Dictionary<Body,double> Cold=new();
    static readonly List<Body> active=new();
    internal static void Serve(Body body,string id,float portion)
    {
        if(!(portion>0))return;
        bool cone=IsCone(id),ice=id==Cocoa,dark=Dark(id);
        body.Drink((cone?7:ice?6:27)*portion);
        body.Eat((cone?20:6)*portion,(cone?2.4f:1.2f)*portion,0);
        body.sicknessAmount+=(cone?(dark?13.5f:3):(dark?12:1.5f))*portion;
        body.happiness+=(cone?(dark?6:3):ice?3.5f:dark?4:2)*portion;
        Cold.TryGetValue(body,out var old);
        Cold[body]=old+(cone?10:ice?15:30)*portion;
        if(body.talker)body.talker.EatGood();
    }
    internal static void Cool(float dt)
    {
        if(Cold.Count==0||dt<=0)return;
        active.Clear();active.AddRange(Cold.Keys);
        foreach(var body in active){
            if(!body){Cold.Remove(body);continue;}
            double left=Cold[body],t=Math.Min(left,dt);
            if(body.temperature>28.5f)body.temperature=Mathf.Max(28.5f,body.temperature-(float)(.2*t));
            if(left<=dt)Cold.Remove(body);else Cold[body]=left-t;
        }
        active.Clear();
    }
}
