using System;
using System.Collections.Generic;
using System.Linq;
using CUCoreLib.Data;
using CUCoreLib.Helpers;
using CUCoreLib.Registries;
using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

[HarmonyPatch]
internal static class CookingPot
{
    internal const string Id="gpd_cookingpot";
    internal const float Capacity=1500;
    internal static Sprite Icon;

    internal static void Register()
    {
        Sprite Load(string key) => AssetLoader.LoadEmbeddedSprite("Kitchen."+key+".png",AssetLoader.PPU_WORLD,typeof(Plugin).Assembly);
        Icon=Load("potItem");
        var mask=Load("potFill");
        if(!Icon || !mask)throw new InvalidOperationException("Missing cooking pot sprites");
        string displayName=L.T("pot.name");
        string description=L.T("pot.description");
        using(LocaleRegistry.BeginOwnerRegistration(Plugin.Id)){
            LocaleRegistry.Register("item",Id,displayName);
            LocaleRegistry.Register("item",Id+"dsc",description);
        }
        using(ItemRegistry.BeginOwnerRegistration(Plugin.Id))
            ItemRegistry.Register(Id,new CustomItemInfo{
                fullName=displayName,description=description,category="tool",tags="tool,belttool,cangetwet",
                weight=2.5f,scaleWeightWithCondition=true,scaleConditionToward=1.5f,
                capacity=Capacity,autoFill=true,defaultContents=new List<LiquidStack>(),
                combineable=true,destroyAtZeroCondition=false,usable=true,rec=new Recognition(0),
                Icon=Icon,LiquidMask=mask,DropPool=DropPool.AllTraders|DropPool.DropCapsule|DropPool.CapsuleContainer,MetamorphicDrop=false,
                value=20,SpawnFrequency=1,untradeable=false,
                useAction=Drink
            });
        using(RecipeRegistry.BeginOwnerRegistration(Plugin.Id)){
            RecipeRegistry.Register(new Recipe{
                INT=8,category=Recipes.RecipeCategory.Tools,result=new RecipeResult{id=Id,resultCondition=0},
                items=new List<RecipeItem>{
                    Part("scrappanel"),Part("scrappanel"),Part("scrappanel"),Part("scraptube"),Part("woodpanel"),
                    Liquid("biochem",20),Tool("hammering",1),Tool("cutting",1)
                }
            });
            RecipeRegistry.Register(new Recipe{
                INT=3,category=Recipes.RecipeCategory.Food,
                result=new RecipeResult{id="water",isLiquid=true,resultCondition=500},
                items=new List<RecipeItem>{Vessel(),Liquid("groundwater",500),Tool("heatsource",.5f)}
            });
            RecipeRegistry.Register(new Recipe{
                INT=10,category=Recipes.RecipeCategory.Food,
                result=new RecipeResult{id="fat",isLiquid=true,resultCondition=300},
                items=new List<RecipeItem>{
                    Vessel(),new RecipeItem(.2f){quality="meat"},new RecipeItem(.2f){quality="meat"},
                    Tool("heatsource",1),Tool("cutting",.5f)
                }
            });
        }
    }

    static void Drink(Body body,Item item)
    {
        if(item.TryGetComponent<WaterContainerItem>(out var w) && w.CurrentTotal>0)w.Drink(body,100);
    }
    static RecipeItem Part(string id)=>new(0){specific=true,specificId=id};
    static RecipeItem Vessel()=>new(0){specific=true,specificId=Id,destroyItem=false};
    static RecipeItem Liquid(string id,float amount)=>new(amount){specific=true,specificId=id,isLiquid=true};
    static RecipeItem Tool(string id,float strength)=>new(0){quality=new CraftingQuality(id,strength),destroyItem=false};

    internal static bool IsBatch(Recipe r)=>r?.result!=null && r.result.isLiquid &&
        (r.result.id=="water" || r.result.id=="fat") && r.items?.Count>0 && r.items[0].specificId==Id;

    // Identify only the stock recipes. Other producers of water and fat can still roll traits.
    internal static bool IsPlain(Recipe r)
    {
        var a=r.result;
        if(!a.isLiquid || a.amount!=1 || r.items==null)return false;
        bool Has(string id,float strength,bool consumed=false,float condition=0) =>
            r.items.Any(x=>!x.isLiquid && x.quality?.id==id && x.quality.amount==strength &&
                x.destroyItem==consumed && x.minimumCondition==condition);
        if(a.id=="water" && a.resultCondition==50 && r.items.Count==2)
            return Has("heatsource",.1f) && r.items.Any(x=>x.isLiquid && x.specificId=="groundwater" && x.minimumCondition==50);
        return a.id=="fat" && a.resultCondition==100 && r.items.Count==3 && Has("meat",1,true,.2f) &&
               Has("heatsource",1) && Has("cutting",.5f);
    }

    // Locale.GetItem is used by the recipe UI. Inventory labels also read ItemInfo directly.
    [HarmonyPatch(typeof(Locale),nameof(Locale.GetItem)),HarmonyPrefix]
    static bool Label(string __0,ref string __result)
    {
        if(__0!=Id && __0!=Id+"dsc")return true;
        __result=L.T(__0==Id?"pot.name":"pot.description");
        return false;
    }
    internal static void RefreshLabel()
    {
        if(Item.GlobalItems==null || !Item.GlobalItems.TryGetValue(Id,out var def))return;
        def.fullName=L.T("pot.name");
        def.description=L.T("pot.description");
    }

    [HarmonyPatch(typeof(Recipe),nameof(Recipe.simpleName),MethodType.Getter),HarmonyPostfix]
    static void SimpleName(Recipe __instance,ref string __result)=>Name(__instance,ref __result);
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.fullName),MethodType.Getter)]
    [HarmonyPostfix]
    static void Name(Recipe __instance,ref string __result)
    {
        if(__instance.result==null || (!IsBatch(__instance) && __instance.result.id!=Id))return;
        string prefix=__result.StartsWith("<sprite index=25>",StringComparison.Ordinal)?"<sprite index=25>":"";
        __result=prefix+L.T(__instance.result.id==Id?"pot.name":"pot."+__instance.result.id);
    }
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.description),MethodType.Getter),HarmonyPostfix]
    static void Description(Recipe __instance,ref string __result)
    {
        if(IsBatch(__instance))__result=L.T("pot."+__instance.result.id+".desc");
    }
}
