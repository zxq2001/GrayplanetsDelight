using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using static GrayplanetsDelight.Desserts;
namespace GrayplanetsDelight;

// The machine is a real vanilla transfer endpoint. The saved reservoir also
// stores quality and progress, and remains readable from the first test build.
[HarmonyPatch]
internal static class FreezerPort
{
    internal static int Slot(string id)=>id switch {Milk=>0,Chocolate=>1,Ice=>2,Cocoa=>3,_=>-1};
    [HarmonyPatch(typeof(Item),"Awake"),HarmonyPostfix]
    internal static void Attach(Item __instance)
    {
        if(__instance.id!=Machine)return;
        // CUCoreLib initializes a declared bottle's condition to its fill
        // level on every pickup. Keep the electrical tool preset intact.
        if(!__instance.TryGetComponent<WaterContainerItem>(out var w))
            w=__instance.gameObject.AddComponent<WaterContainerItem>();
        Mirror(__instance,Freezer.Get(__instance));
    }
    internal static void Mirror(Item item,Reservoir tank)
    {
        if(!item || item.id!=Machine || !item.TryGetComponent<WaterContainerItem>(out var w))return;
        w.stack??=new();
        w.stack.Clear();
        if(tank==null)return;
        for(int k=0;k<4;k++)if(tank.ml[k]>0)w.stack.Add(new LiquidStack(Reservoir.Ids[k],tank.ml[k]));
        if(tank.other!=null)foreach(var pair in tank.other)w.stack.Add(new LiquidStack(pair.Key,pair.Value.ml));
    }
    [HarmonyPatch(typeof(WaterContainerItem),nameof(WaterContainerItem.Capacity),MethodType.Getter),HarmonyPostfix]
    static void Capacity(Item ___item,ref float __result)
    {
        if(___item && ___item.id==Machine)__result=1000;
    }
    [HarmonyPatch(typeof(WaterContainerItem),nameof(WaterContainerItem.UpdateCondition)),HarmonyPrefix]
    static bool BatteryOwnsCondition(Item ___item)=>!___item || ___item.id!=Machine;
    [HarmonyPatch(typeof(Item),nameof(Item.SetCondition)),HarmonyPrefix]
    static bool SetCharge(Item __instance,float __0)
    {
        if(__instance.id!=Machine)return true;
        __instance.condition=__0;
        return false;
    }

    // A full cooking pot is both a tool and a liquid source. During the
    // inventory hit test only, let it reach CombineItems before the stock
    // "tool on battery" shortcut can eject the cell. Empty tools still work.
    [HarmonyPatch(typeof(PlayerCamera),"TryPerformInventoryAction"),HarmonyPrefix,
        HarmonyPriority(Priority.First+100),HarmonyBefore("CasualtiesMP","org.bepinex.plugins.qol.liquidquicktransfer")]
    static void Drag(PlayerCamera __instance,RaycastResult __0,List<RaycastResult> __1,out BatteryItem __state)
    {
        __state=null;
        var from=__instance.dragItem;
        if(!from||!from.Stats.HasTag("tool")||!from.TryGetComponent<WaterContainerItem>(out var w)||w.CurrentTotal<=0||
            !__0.gameObject||!__0.gameObject.TryGetComponent<InvButton>(out var button)||!button.Overlaps(__1))return;
        var to=button.GetItem();
        if(!to||to==from||to.id!=Machine||!to.battery)return;
        __state=to.battery;to.battery=null;
    }
    [HarmonyPatch(typeof(PlayerCamera),"TryPerformInventoryAction"),HarmonyFinalizer]
    static void Restore(BatteryItem __state)
    {
        if(__state)__state.GetComponent<Item>().battery=__state;
    }

    // A paused machine can pour normally. Only a running batch reserves its contents.
    internal static bool Busy(Item i)=>i && i.id==Machine && Freezer.Get(i)?.running==true;
    [HarmonyPatch(typeof(RecipeItem),nameof(RecipeItem.GetMatchingItem)),HarmonyPrefix,
        HarmonyPriority(Priority.First+100)]
    static void Reserve(RecipeItem __instance,List<Item> __0,ref List<Item> __1)
    {
        if(!__instance.isLiquid || __0==null)return;
        List<Item> skip=null;
        foreach(var i in __0)if(Busy(i)){
            skip??=__1==null?new List<Item>():new List<Item>(__1);
            skip.Add(i);
        }
        if(skip!=null)__1=skip;
    }
    [HarmonyPatch(typeof(RecipeItem),nameof(RecipeItem.DoesUseItemType)),HarmonyPrefix]
    static bool Candidate(RecipeItem __instance,Item __0,ref bool __result)
    {
        if(!__instance.isLiquid || !Busy(__0))return true;
        __result=false;
        return false;
    }
    static bool Blocked(Body body,Item to,Item from)
    {
        var machine=Busy(to)?to:Busy(from)?from:null;
        if(!machine)return false;
        if(body && PlayerCamera.main && PlayerCamera.main.body==body)Freezer.Reject(machine);
        return true;
    }
    // Check the drag before vanilla's space check, so a running full machine
    // gives the same sound in both directions. Keep battery/tool actions intact.
    [HarmonyPatch(typeof(Body),nameof(Body.CombineItems)),HarmonyPrefix,
        HarmonyPriority(Priority.First+100),HarmonyBefore("CasualtiesMP")]
    static bool Combine(Body __instance,Item __0,Item __1)
    {
        if(!__0 || !__1 || __0==__1 || (__0.id!=Machine && __1.id!=Machine))return true;
        if(!__0.GetComponent<WaterContainerItem>() || !__1.GetComponent<WaterContainerItem>())return true;
        return !Blocked(__instance,__0,__1);
    }
    [HarmonyPatch(typeof(PlayerCamera),nameof(PlayerCamera.StartLiquidTransfer)),HarmonyPrefix]
    static bool Open(PlayerCamera __instance,WaterContainerItem __0,WaterContainerItem __1)=>
        !Blocked(__instance.body,__0.GetComponent<Item>(),__1.GetComponent<Item>());

    // The standard dial, quick pour and Together receiver all use CombineLiquids.
    // Check again on commit in case another player started the machine.
    internal static bool PrepareTransfer(Body body,WaterContainerItem to,WaterContainerItem from,LiquidFlow.Pour flow)
    {
        var target=to.GetComponent<Item>();var source=from.GetComponent<Item>();
        if(target.id!=Machine && source.id!=Machine)return true;
        if(Blocked(body,target,source))return false;
        flow.From=from;
        if(Freezer.Get(source) is Reservoir t){
            // Vanilla drains first. Snapshot the qualities before any row disappears.
            flow.Values=new();
            foreach(var row in from.stack)flow.Values[row.liquidId]=t.QualityOf(row.liquidId);
        }
        return true;
    }
    [HarmonyPatch(typeof(WaterContainerItem),nameof(WaterContainerItem.AddLiquid)),HarmonyPrefix,HarmonyPriority(Priority.First+100)]
    static bool CheckLoad(Item ___item,string __0,ref float __1,ref float __result)
    {
        if(!___item || ___item.id!=Machine)return true;
        if(!Busy(___item) && !string.IsNullOrEmpty(__0) && __1>0 && !float.IsInfinity(__1))return true;
        // HarmonyX still runs Together's fast liquid prefix after a skip.
        __1=__result=0;return false;
    }
    internal static void Added(Item i,string id,float amount,Batch q)
    {
        if(Online.Client)return;
        var t=Freezer.Get(i)??new Reservoir();
        t.Add(id,amount,q);
        Freezer.Save(i,t);
    }
    [HarmonyPatch(typeof(WaterContainerItem),nameof(WaterContainerItem.DrainAll)),HarmonyPrefix]
    static bool Empty(Item ___item)=>!Busy(___item);
    static int lastDumpFrame=-2;
    [HarmonyPatch(typeof(WaterContainerItem),nameof(WaterContainerItem.Drain)),HarmonyPrefix]
    static bool Protect(WaterContainerItem __instance,Item ___item,List<float> __0)
    {
        if(Busy(___item)){
            // The inventory dump target calls Drain every frame while hovered.
            if(PlayerCamera.main && PlayerCamera.main.dragItem==___item){
                if(Time.frameCount>lastDumpFrame+1)Freezer.Reject(___item);
                lastDumpFrame=Time.frameCount;
            }
            return false;
        }
        if(__0==null || __0.Count!=__instance.stack.Count)return true;
        if((!___item || ___item.id!=Machine) && LiquidFlow.Source?.From!=__instance)return true;
        for(int j=0;j<__0.Count;j++){
            float left=__instance.stack[j].amount-__0[j];
            // Vanilla drops all rows under 0.5 mL, including traces in a mixture.
            if(left>0 && left<.5f){Freezer.Drain(__instance,__0);return false;}
        }
        return true;
    }
}
