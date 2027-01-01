using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

[HarmonyPatch]
internal static class Eating
{
    sealed class Bite
    {
        public Body body;
        public Batch effects;
        public bool rejected;
        public bool took;
        public bool hunger,hydration,mass;

        public void AddMissing(double[] result,double fraction)
        {
            var rules=Plugin.Rules;
            if(!hunger)result[0]+=rules.Flat(0,effects.v[0])*fraction;
            if(!hydration)result[1]+=rules.Flat(1,effects.v[1])*fraction;
            if(!mass)result[6]+=WeightPercent(rules.Flat(6,effects.v[6]),body.weightOffset)*fraction;
        }
    }
    static Bite bite;
    static double[] sip;
    [HarmonyPatch(typeof(Body),"UseItem"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Inventory(IEnumerable<CodeInstruction> instructions)=>WrapUse(instructions,nameof(Use));
    [HarmonyPatch(typeof(Body),"UseItemInHand"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Hand(IEnumerable<CodeInstruction> instructions)=>WrapUse(instructions,nameof(Use));
    internal static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions)=>WrapUse(instructions,nameof(Relay));
    static IEnumerable<CodeInstruction> WrapUse(IEnumerable<CodeInstruction> instructions,string method)
    {
        int hits=0;
        foreach(var c in instructions){
            if(c.Calls(AccessTools.Method(typeof(ItemInfo.Use),"Invoke"))){
                c.opcode=OpCodes.Call;
                c.operand=AccessTools.Method(typeof(Eating),method);
                hits++;
            }
            yield return c;
        }
        if(hits!=1)Plugin.Log.LogWarning("Item use callback count "+hits);
    }
    static void Use(ItemInfo.Use original,Body body,Item item)=>Invoke(original,body,item,false);
    static void Relay(ItemInfo.Use original,Body body,Item item)=>Invoke(original,body,item,true);
    static void Invoke(ItemInfo.Use original,Body body,Item item,bool relay)
    {
        var previous=bite;
        var old=LiquidFlow.Source;
        var data=Quality.Get(item);
        float before=item.condition;
        var previousMeal=Meal.Current;
        int blueprint=item.id=="blueprint" && item.TryGetComponent<BlueprintScript>(out var s)?s.recipeIndex:-1;
        bite=data?.solid!=null?new Bite{body=body,effects=data.solid}:null;
        Meal.Current=Meal.Before(body,item,relay);
        if(item.id=="liquidcentrifuge")LiquidFlow.Source=new LiquidFlow.Pour{Values=data?.drinks};
        try {
            original(body,item);
            // A client's locally spawned paper can have a different random recipe.
            // Only the host resolves the item. Clients use the team's confirmed unlock.
            if(blueprint>=0 && item && item.condition<before && !Online.Client)Craft.Learn(blueprint);
            if(bite!=null && bite.took && !bite.rejected && (!item || item.condition<before))
            {
                double fraction=Desserts.IsCone(data.id)?Math.Min(1,before*2):1;
                var delta=Plugin.Rules.Dose(bite.effects,Plugin.Rules.Serving*fraction);
                bite.AddMissing(delta,fraction);
                Apply(body,delta);
            }
            Meal.Finish(body,item);
        } finally {
            bite=previous;LiquidFlow.Source=old;
            var pending=Meal.Current;Meal.Current=previousMeal;
            pending?.ReleaseSound();
        }
    }
    internal static double WeightPercent(double value,float offset) =>
        value<=0 ? value : -value*Math.Clamp(offset/50d,-1d,1d);

    [HarmonyPatch(typeof(Body),"Eat",typeof(float),typeof(float),typeof(int)),HarmonyPrefix,HarmonyPriority(Priority.Last)]
    static void Eat(Body __instance,ref float __0,ref float __1,int __2)
    {
        Meal.Current?.Taste(__instance,__instance.charType==2 && __2==2);
        if(bite==null || bite.body!=__instance)return;
        if(__instance.charType==2 && __2==2){bite.rejected=true;return;}
        bite.took=true;
        if(__0>0){bite.hunger=true;__0*=(float)(1+bite.effects.v[0]/100);}
        if(__1>0){
            bite.mass=true;
            __1*=(float)(1+WeightPercent(bite.effects.v[6],__instance.weightOffset)/100);
        }
    }
    [HarmonyPatch(typeof(Body),"Drink"),HarmonyPrefix]
    static void Drink(Body __instance,ref float __0)
    {
        Meal.Current?.Taste(__instance,false);
        if(bite==null || bite.body!=__instance)return;
        bite.took=true;
        if(__0>0){bite.hydration=true;__0*=(float)(1+bite.effects.v[1]/100);}
    }

    [HarmonyPatch(typeof(WaterContainerItem),"Drink"),HarmonyPrefix]
    static void BeginSip(WaterContainerItem __instance,Body __0,string __2,out double[] __state)
    {
        Meal.Current?.Sip(__0,__instance,__2);
        __state=sip;
        sip=Quality.Get(__instance.GetComponent<Item>())?.drinks!=null?new double[8]:null;
    }
    [HarmonyPatch(typeof(WaterContainerItem),"Drink"),HarmonyPostfix]
    static void FinishSip(Body __0){if(sip!=null)Apply(__0,sip);}
    [HarmonyPatch(typeof(WaterContainerItem),"Drink"),HarmonyFinalizer]
    static void EndSip(double[] __state)=>sip=__state;

    [HarmonyPatch(typeof(WaterContainerItem),"Drink"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> PerLiquid(IEnumerable<CodeInstruction> instructions)
    {
        var codes=instructions.ToList();
        var field=AccessTools.Field(typeof(LiquidStack),"liquidId");
        int k=codes.FindIndex(c=>c.LoadsField(field));
        int invoke=codes.FindIndex(c=>c.Calls(AccessTools.Method(typeof(LiquidType.OnDrink),"Invoke")));
        if(k<2 || !codes[k-2].opcode.Name.StartsWith("ldloc") || invoke<k)throw new InvalidOperationException("Liquid loop signature changed");
        codes[invoke].opcode=OpCodes.Call;
        codes[invoke].operand=AccessTools.Method(typeof(Eating),nameof(Consume));
        codes.InsertRange(invoke,new[]{new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(codes[k-2].opcode,codes[k-2].operand)});
        return codes;
    }
    static void Consume(LiquidType.OnDrink original,float ml,Body body,WaterContainerItem w,int index)
    {
        var previous=bite;
        var batch=sip==null?null:Quality.Liquid(w.GetComponent<Item>(),w.stack[index].liquidId);
        bite=batch==null?null:new Bite{body=body,effects=batch};
        float initialWeight=body.weightOffset;
        try {
            original(ml,body);
            if(batch!=null && ml>0 && !bite.rejected){
                // Some vanilla drinks add weight directly instead of calling Body.Eat.
                if(!bite.mass && body.weightOffset>initialWeight){
                    bite.mass=true;
                    sip[6]+=(body.weightOffset-initialWeight)*WeightPercent(batch.v[6],initialWeight)/100;
                }
                bite.AddMissing(sip,ml/Plugin.Rules.Serving);
                foreach(int i in RuleBook.Fixed)sip[i]+=batch.v[i]*ml/Plugin.Rules.Serving;
            }
        }finally{bite=previous;}
    }
    static void Apply(Body b,double[] v)
    {
        if(v[0]!=0)b.hunger=Mathf.Clamp(b.hunger+(float)v[0],-50,125);
        if(v[1]!=0)b.thirst=Mathf.Clamp(b.thirst+(float)v[1],-50,250);
        if(v[6]!=0)b.weightOffset=Mathf.Clamp(b.weightOffset+(float)v[6],-80,100);
        if(v[3]!=0) b.happiness+=(float)v[3];
        if(v[4]!=0) b.energy=Mathf.Clamp(b.energy+(float)v[4],0,100);
        if(v[5]!=0) b.temperature+=(float)Math.Min(v[5],Math.Max(0,Plugin.Rules.WarmLimit-b.temperature));
        if(v[7]!=0) b.sicknessAmount=Mathf.Clamp(b.sicknessAmount+(float)v[7],0,100);
    }
}

// On the last bite the physical item is consumed at the resting hand before
// the visual hand moves. Skip only the two break effects at that old position.
[HarmonyPatch(typeof(Item),"Update")]
internal static class BiteParticles
{
    static readonly ConditionalWeakTable<Item,object> eaten=new();
    internal static void Consumed(Item item)=>eaten.GetOrCreateValue(item);
    static bool LastBite(Item item)=>eaten.TryGetValue(item,out _);

    [HarmonyTranspiler]
    static IEnumerable<CodeInstruction> SuppressBreak(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();
        int start=code.FindIndex(c=>c.opcode==OpCodes.Ldstr && (string)c.operand=="ItemBreakParticle");
        if(start<1 || code[start-1].opcode.FlowControl!=FlowControl.Cond_Branch ||
           code[start-1].operand is not Label skip)return code;
        int dust=code.FindIndex(start,c=>c.opcode==OpCodes.Ldstr && (string)c.operand=="DustMini");
        if(dust<0 || dust-start>48)return code;
        int end=code.FindIndex(dust,c=>c.opcode==OpCodes.Pop)+1;
        if(end<=dust || end+2>=code.Count || !code[end].IsLdarg(0) ||
           !code[end+2].Calls(AccessTools.Method(typeof(UnityEngine.Object),"Destroy",new[]{typeof(UnityEngine.Object)})))return code;
        code.InsertRange(start,new[]{
            new CodeInstruction(OpCodes.Ldarg_0),
            CodeInstruction.Call(typeof(BiteParticles),nameof(LastBite)),
            new CodeInstruction(OpCodes.Brtrue,skip)
        });
        return code;
    }
}
