using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace GrayplanetsDelight;

// QoL plans on private CraftItem copies. A normal liquid output would create a
// new virtual bottle every step and leave the pot empty forever. Update only
// the chosen simulated row; the live recipe verifies all inputs again.
internal static class PotPlanning
{
    static FieldInfo items,id,liquids,actual,amount,liquidId,condition;
    static MethodInfo unavailable,fromLiquid;
    sealed class Step
    {
        internal int Index=-1;
        internal float Volume;
        internal Recipe Recipe;
    }
    static Step active;

    internal static void Install()
    {
        var inv=AccessTools.TypeByName("QoL_Unknown.CraftInventory");
        var planner=AccessTools.TypeByName("QoL_Unknown.CraftPlanner");
        var it=AccessTools.TypeByName("QoL_Unknown.CraftItem");
        var liquid=AccessTools.TypeByName("QoL_Unknown.CraftLiquid");
        if(inv==null || planner==null || it==null || liquid==null)return;
        items=AccessTools.Field(inv,"items");
        id=AccessTools.Field(it,"Id");
        actual=AccessTools.Field(it,"Actual");
        condition=AccessTools.Field(it,"Condition");
        liquids=AccessTools.Field(it,"Liquids");
        amount=AccessTools.Field(liquid,"Amount");
        liquidId=AccessTools.Field(liquid,"Id");
        unavailable=AccessTools.Method(inv,"IsUnavailable");
        fromLiquid=AccessTools.Method(it,"FromLiquidResult");
        // QoL predicts craftability and batch limits from copies, bypassing
        // RecipeItem.GetMatchingItem. Hide the liquids on that copy only.
        var snapshot=AccessTools.Method(it,"FromItem",new[]{typeof(Item)});
        if(snapshot!=null && liquids!=null)
            Plugin.H.Patch(snapshot,postfix:Plugin.Hook(typeof(PotPlanning),nameof(ReserveFreezer)));
        var find=AccessTools.Method(inv,"Find",new[]{typeof(RecipeItem)});
        var plan=AccessTools.Method(planner,"TryPlanOne");
        var key=AccessTools.Method(planner,"AutoCraftKey");
        var produce=AccessTools.Method(inv,"Produce");
        if(items==null || id==null || actual==null || condition==null || liquids==null || amount==null ||
            liquidId==null || unavailable==null || fromLiquid==null || find==null || plan==null || key==null || produce==null){
            Plugin.Log.LogWarning("QoL pot capacity prediction unavailable. Live checks remain enabled.");
            return;
        }
        HarmonyMethod Patch(string name)=>Plugin.Hook(typeof(PotPlanning),name);
        Plugin.H.Patch(plan,prefix:Patch(nameof(Begin)),finalizer:Patch(nameof(End)));
        Plugin.H.Patch(key,prefix:Patch(nameof(NoAutoPot)));
        Plugin.H.Patch(find,prefix:Patch(nameof(Choose)));
        Plugin.H.Patch(produce,prefix:Patch(nameof(Produce)));
    }

    static void ReserveFreezer(Item __0,object __result)
    {
        if(FreezerPort.Busy(__0) && __result!=null && liquids.GetValue(__result) is IList copy)copy.Clear();
    }

    static void Begin(Recipe __0,out Step __state)
    {
        __state=active;
        active=CookingPot.IsBatch(__0)?new Step{Recipe=__0}:null;
    }
    static void End(Step __state)=>active=__state;
    static bool NoAutoPot(RecipeItem __0,ref string __result)
    {
        if(!PotBatch.Vessel(__0))return true;
        __result=null;
        return false;
    }

    static bool Choose(object __instance,RecipeItem __0,ref int __result)
    {
        bool vessel=PotBatch.Vessel(__0);
        if(!vessel && !PotBatch.WaterSource(__0))return true;
        var rows=(IList)items.GetValue(__instance);
        int winner=-1,best=int.MaxValue;
        float volume=0;
        for(int i=0;i<rows.Count;i++){
            var row=rows[i];
            if((string)id.GetValue(row)!=CookingPot.Id || (bool)unavailable.Invoke(__instance,new object[]{i}))continue;
            var contents=(IList)liquids.GetValue(row);
            if(contents.Count>1)continue;
            var first=contents.Count==0?null:contents[0];
            string kind=first==null?null:(string)liquidId.GetValue(first);
            float ml=first==null?0:(float)amount.GetValue(first);
            var source=(Item)actual.GetValue(row);
            bool protect=source && PotBatch.Protected(source,__0.ignoredId);
            int rank=PotBatch.Rank(__0.ignoredId,kind,ml,protect);
            if(rank<0 || rank>=best || (!vessel && rank!=0))continue;
            winner=i;best=rank;
            volume=rank==0?ml:ml+(__0.ignoredId=="water"?500:300);
        }
        if(!vessel && winner<0)return true;
        if(vessel && active!=null && active.Recipe.items[0]==__0){
            active.Index=winner;active.Volume=volume;
        }
        __result=winner;
        return false;
    }

    static bool Produce(object __instance,Recipe __0)
    {
        if(active==null || active.Recipe!=__0 || active.Index<0)return true;
        var rows=(IList)items.GetValue(__instance);
        var prior=rows[active.Index];
        // Clones can share an empty liquid list. Never mutate the original.
        var filled=fromLiquid.Invoke(null,new object[]{__0.result.id,active.Volume});
        id.SetValue(filled,CookingPot.Id);
        actual.SetValue(filled,actual.GetValue(prior));
        condition.SetValue(filled,active.Volume/CookingPot.Capacity);
        rows[active.Index]=filled;
        return false;
    }
}
