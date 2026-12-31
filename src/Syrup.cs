using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;

namespace GrayplanetsDelight;

[HarmonyPatch]
internal static class Syrup
{
    internal const string Id="gpd_syrup";
    internal static readonly Dictionary<string,int> Points=new(){
        ["sap"]=100,["chocolatemilk"]=50,["refinedjuice"]=50,
        ["soda"]=40,["lemonade"]=40,["icetea"]=40,["producejuice"]=40,["energydrink"]=40,
        ["applejuice"]=25,["orangejuice"]=25,["sportsdrink"]=20
    };
    internal static bool Is(Recipe r)=>r?.result?.id=="pancake" && RecipeIdentity.Original(r)!=null;
    internal static bool Denied(Recipe r)=>Is(r)&&Catalog.Blocked(RecipeIdentity.Original(r));
    [HarmonyPatch(typeof(Locale),nameof(Locale.GetOther)),HarmonyPrefix]
    static bool Name(string __0,ref string __result)
    {
        if(__0!="cq"+Id)return true;
        __result=L.T("syrup");return false;
    }
    internal static void Setup()
    {
        foreach(var a in Points){
            if(!Liquids.Registry.TryGetValue(a.Key,out var l))continue;
            l.qualities??=new();
            if(!l.qualities.Any(q=>q.id==Id))l.qualities.Add(new CraftingQuality(Id,a.Value*.01f));
        }
        foreach(var r in Recipes.recipes){
            if(r.result?.id!="pancake"||r.items?.Count!=4||r.items[3].specificId!="sap"||
                r.items[3].minimumCondition!=100||r.items[2].quality?.id!="water"||
                r.items[1].quality?.id!="flour"||r.items[0].quality?.id!="heatsource"||Is(r))continue;
            RecipeIdentity.Preserve(r);
            r.items[3]=new RecipeItem(0){isLiquid=true,quality=new CraftingQuality(Id,100)};
        }
    }
}
