using System;
using System.Collections.Generic;
using HarmonyLib;

namespace GrayplanetsDelight;

/// <summary>Capture actual inputs before a workstation consumes them. Use once per craft.</summary>
public sealed class CraftIngredients
{
    readonly List<Batch> solids=new();
    readonly Dictionary<string,(Batch value,double ml)> liquids=new();
    internal readonly Recipe Recipe;
    public CraftIngredients() {}
    internal readonly PotBatch Pot;
    readonly bool plain;
    internal CraftIngredients(Recipe recipe)
    {
        Recipe=recipe;
        plain=recipe?.result!=null && CookingPot.IsPlain(recipe);
        if(CookingPot.IsBatch(recipe))Pot=new PotBatch(recipe);
    }

    public void AddSolid(Item item)
    {
        if(item && Quality.Get(item)?.solid is Batch b)solids.Add(b);
    }

    public void AddLiquid(Item container,string id,double ml)
    {
        if(!container || string.IsNullOrEmpty(id) || !(ml>0) || double.IsInfinity(ml))return;
        AddPortion(id,Quality.Liquid(container,id),ml);
    }
    internal void AddPortion(string id,Batch quality,double ml)
    {
        liquids.TryGetValue(id,out var old);
        liquids[id]=(Batch.Mix(old.value,old.ml,quality,ml,id),old.ml+ml);
    }

    internal IEnumerable<Batch> Contributions()
    {
        foreach(var b in solids)yield return b;
        foreach(var row in liquids.Values)
            if(row.value!=null)yield return Plugin.Rules.Rate(row.value.v);
    }

    // Match RecipeItem.UseItem's first eligible liquid, including quality-to-mL conversion.
    internal void Capture(RecipeItem input,Item item)
    {
        if(plain || !item)return;
        Pot?.Record(input,item);
        if(!input.isLiquid){
            if(input.destroyItem)AddSolid(item);
            return;
        }
        if(!item.TryGetComponent<WaterContainerItem>(out var w))return;
        if(input.specific){
            AddLiquid(item,input.specificId,Math.Min(input.minimumCondition,w.AmountOf(input.specificId)));
            return;
        }
        foreach(var row in w.stack){
            if(!Liquids.Registry.TryGetValue(row.liquidId,out var liquid))continue;
            var match=Item.GetQualityThatMeetsCriteria(input.quality,liquid.GetScaledQualities(row.amount));
            if(match==null)continue;
            AddLiquid(item,row.liquidId,row.amount*Math.Clamp(input.quality.amount/match.amount,0f,1f));
            break;
        }
    }
}

[HarmonyPatch]
internal static class IngredientCapture
{
    internal static CraftIngredients Local,Host;
    [HarmonyPatch(typeof(Recipe),"TryMake"),HarmonyPrefix,HarmonyPriority(Priority.First)]
    static void Begin(Recipe __instance,out CraftIngredients __state)
    {
        __state=Local;
        Local=new CraftIngredients(__instance);
    }
    [HarmonyPatch(typeof(Recipe),"TryMake"),HarmonyFinalizer]
    static void End(CraftIngredients __state)=>Local=__state;

    [HarmonyPatch(typeof(RecipeItem),"UseItem"),HarmonyPrefix]
    static bool Spend(RecipeItem __instance,Item __0)
    {
        var active=Host??Local;
        if(active==null || !active.Recipe.items.Contains(__instance))return true;
        if(Host==null)active.Capture(__instance,__0);
        // Pour drains the complete batch exactly once, on either side of vanilla spending.
        return !(active.Pot?.Direct==true && __instance.isLiquid &&
            __instance.specificId=="groundwater" && active.Pot.Target.GetComponent<Item>()==__0);
    }

    internal static void Lift(List<Item> __0,Recipe __1)
    {
        Host=new CraftIngredients(__1);
        for(int i=0;i<__0.Count;i++)Host.Capture(__1.items[i],__0[i]);
    }
}
