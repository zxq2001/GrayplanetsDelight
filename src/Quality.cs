using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

internal sealed class Payload
{
    public int version=3;
    public string id;
    public Batch solid;
    [Newtonsoft.Json.JsonProperty(NullValueHandling=Newtonsoft.Json.NullValueHandling.Ignore)]
    public Reservoir tank;
    public Dictionary<string,Batch> drinks;
    public Payload Clone()=>new Payload{id=id,solid=solid,tank=tank?.Copy(),drinks=drinks==null?null:new Dictionary<string,Batch>(drinks)};
    static bool Allowed(Dictionary<string,int> catalog,string key,Batch b)
    {
        // Inheritance may add any group outside the random pool. Decay is checked separately.
        return b?.v?.Length==8 && catalog.ContainsKey(key);
    }
    public bool Valid(Item item,bool strict)
    {
        if(version==1 || version==2){
            RuleBook.UpgradeNutrition(solid,version);
            if(drinks!=null)foreach(var batch in drinks.Values)RuleBook.UpgradeNutrition(batch,version);
            version=3;
        }
        if(version!=3 || id!=item.id)return false;
        if(tank!=null)return id==Desserts.Machine && solid==null && drinks==null && tank.Valid(strict);
        if(solid!=null)return drinks==null && !item.GetComponent<WaterContainerItem>() &&
            (!strict || (Allowed(Catalog.Items,id,solid) && (solid.v[2]==0 || item.Stats.rotSpeed>0))) &&
            Plugin.Rules.Valid(solid,false,strict);
        return drinks!=null && drinks.Count>0 && drinks.Count<=128 && item.GetComponent<WaterContainerItem>() &&
            drinks.All(kv=>!string.IsNullOrEmpty(kv.Key) && (!strict || Allowed(Catalog.Liquids,kv.Key,kv.Value)) &&
                Plugin.Rules.Valid(kv.Value,true,strict));
    }
}

[HarmonyPatch]
internal static class Quality
{
    internal static readonly Dictionary<Item,Payload> Map=new();
    internal static Payload Get(Item i)=>i!=null && Map.TryGetValue(i,out var x)?x:null;
    internal static Batch Liquid(Item item,string id)
    {
        var p=Get(item);
        if(p?.tank!=null)return p.tank.QualityOf(id);
        var d=p?.drinks;
        return d!=null && id!=null && d.TryGetValue(id,out var b)?b:null;
    }
    internal static void Set(Item item,Payload p)
    {
        if(p==null) Map.Remove(item);
        else Map[item]=p;
        if(item && item.id==Desserts.Machine)FreezerPort.Mirror(item,p?.tank);
        Online.Changed(item);
    }
    internal static void SetSolid(Item i,Batch batch)
    {
        if(batch==null)return;
        Craft.BeforeChange(i);
        Set(i,new Payload{id=i.id,solid=batch});
    }
    internal static void SetLiquid(Item i,string id,Batch batch)
    {
        if(Batch.Equal(Liquid(i,id),batch))return;
        Craft.BeforeChange(i);
        var data=Get(i)?.Clone()??new Payload{id=i.id};
        data.drinks??=new Dictionary<string,Batch>();
        if(batch==null)data.drinks.Remove(id);
        else data.drinks[id]=batch;
        Set(i,data.drinks.Count==0?null:data);
    }

    [HarmonyPatch(typeof(Item),"OnDestroy"),HarmonyPrefix]
    static void Destroy(Item __instance)
    {
        Map.Remove(__instance);
        Online.Forget(__instance);
    }

    [HarmonyPatch(typeof(Body),"CanCombine"),HarmonyPostfix]
    static void PreventExchange(Item __0,Item __1,ref bool __result)
    {
        if(__result && __0 && __1 && !Batch.Equal(Get(__0)?.solid,Get(__1)?.solid))__result=false;
    }

}

[HarmonyPatch]
internal static class Decay
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Item),"HandleDecay");
        yield return AccessTools.Method(typeof(Item),"TimeUntilDecayed");
    }
    [HarmonyPrefix,HarmonyPriority(Priority.First),HarmonyBefore("CasualtiesMP")]
    static void DecayBegin(Item __instance,out float? __state)
    {
        __state=null;
        if(Quality.Map.Count==0 || !Quality.Map.TryGetValue(__instance,out var data) || data.solid==null)return;
        double value=data.solid.v[2];
        if(value==0)return;
        __state=__instance.decayMultiplier;
        __instance.decayMultiplier*=(float)(1+value/100);
    }
    [HarmonyFinalizer]
    static void DecayEnd(Item __instance,float? __state)
    {
        if(__state.HasValue)__instance.decayMultiplier=__state.Value;
    }
}

[HarmonyPatch]
internal static class LiquidFlow
{
    internal sealed class Pour
    {
        internal WaterContainerItem Target,From;
        internal Dictionary<string,Batch> Values;
    }
    internal static Pour Source;
    [HarmonyPatch(typeof(Body),"CombineLiquids"),HarmonyPrefix,HarmonyPriority(Priority.First)]
    static bool Start(Body __instance,WaterContainerItem __0,WaterContainerItem __1,ref float __2,out Pour __state)
    {
        __state=Source;
        if(!__0 || !__1 || __0==__1)return false;
        Source=new Pour{Target=__0,Values=Quality.Get(__1.GetComponent<Item>())?.drinks};
        return FreezerPort.PrepareTransfer(__instance,__0,__1,Source);
    }
    [HarmonyPatch(typeof(Body),"CombineLiquids"),HarmonyFinalizer]
    static void End(Pour __state)=>Source=__state;

    // Together replaces AddLiquid in a prefix. Its returned volume still tells us exactly how much arrived.
    [HarmonyPatch(typeof(WaterContainerItem),"AddLiquid"),HarmonyPostfix]
    static void Added(WaterContainerItem __instance,string __0,float __result)
    {
        if(!(__result>0) || Online.Client || string.IsNullOrEmpty(__0))return;
        var item=__instance.GetComponent<Item>();
        Craft.LiquidAdded(__0);
        var old=Quality.Liquid(item,__0);
        Batch incoming=null;
        if(Source!=null && (Source.Target==null || Source.Target==__instance)){
            Source.Values?.TryGetValue(__0,out incoming);
        }else incoming=Craft.Incoming(__0);
        if(item.id==Desserts.Machine){FreezerPort.Added(item,__0,__result,incoming);return;}
        if(incoming==null && old==null)return;
        double before=Math.Max(0,__instance.AmountOf(__0)-__result);
        Quality.SetLiquid(item,__0,Batch.Mix(old,before,incoming,__result,__0));
    }
    [HarmonyPatch(typeof(WaterContainerItem),"Drain"),HarmonyPostfix]
    static void Drain(WaterContainerItem __instance) => Prune(__instance);
    [HarmonyPatch(typeof(WaterContainerItem),"DrainAll"),HarmonyPostfix]
    static void All(WaterContainerItem __instance) => Prune(__instance);
    internal static void Prune(WaterContainerItem w)
    {
        if(Quality.Map.Count==0 || Online.Client)return;
        var item=w.GetComponent<Item>();
        if(Freezer.Get(item) is Reservoir t){t.Drained(w);Freezer.Save(item,t);return;}
        var d=Quality.Get(item)?.drinks;
        if(d==null)return;
        foreach(var id in d.Keys)if(w.stack==null || !(w.AmountOf(id)>0))Quality.SetLiquid(item,id,null);
    }
}
