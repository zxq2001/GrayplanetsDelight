using System;
using System.Reflection;
using System.Reflection.Emit;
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
    }
    static Bite bite;
    static double[] sip;
    [HarmonyPatch(typeof(Body),"UseItem"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Inventory(IEnumerable<CodeInstruction> instructions)=>Redirect(instructions);
    [HarmonyPatch(typeof(Body),"UseItemInHand"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Hand(IEnumerable<CodeInstruction> instructions)=>Redirect(instructions);
    internal static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions)
    {
        int hits=0;
        foreach(var c in instructions){
            if(c.Calls(AccessTools.Method(typeof(ItemInfo.Use),"Invoke"))){
                c.opcode=OpCodes.Call;c.operand=AccessTools.Method(typeof(Eating),nameof(Use));hits++;
            }
            yield return c;
        }
        if(hits!=1)Plugin.Log.LogWarning("Item use callback count "+hits);
    }
    static void Use(ItemInfo.Use original,Body body,Item item)
    {
        var previous=bite;
        var old=LiquidFlow.Source;
        var data=Quality.Get(item);
        float before=item.condition;
        int blueprint=item.id=="blueprint" && item.TryGetComponent<BlueprintScript>(out var s)?s.recipeIndex:-1;
        bite=data?.solid!=null?new Bite{body=body,effects=data.solid}:null;
        if(item.id=="liquidcentrifuge")LiquidFlow.Source=new LiquidFlow.Pour{Values=data?.drinks};
        try {
            original(body,item);
            if(blueprint>=0 && item && item.condition<before)Craft.Learn(blueprint);
            if(bite!=null && bite.took && !bite.rejected && (!item || item.condition<before))
                Apply(body,bite.effects.v);
        } finally {bite=previous;LiquidFlow.Source=old;}
    }
    [HarmonyPatch(typeof(Body),"Eat",typeof(float),typeof(float),typeof(int)),HarmonyPrefix,HarmonyPriority(Priority.Last)]
    static void Eat(Body __instance,ref float __0,ref float __1,int __2)
    {
        if(bite==null || bite.body!=__instance)return;
        if(__instance.charType==2 && __2==2){bite.rejected=true;return;}
        bite.took=true;
        if(__0>0)__0*=(float)(1+bite.effects.v[0]/100);
        if(__1>0)__1*=(float)(1+bite.effects.v[6]/100);
    }
    [HarmonyPatch(typeof(Body),"Drink"),HarmonyPrefix]
    static void Drink(Body __instance,ref float __0)
    {
        if(bite==null || bite.body!=__instance)return;
        bite.took=true;
        if(__0>0)__0*=(float)(1+bite.effects.v[1]/100);
    }

    [HarmonyPatch(typeof(WaterContainerItem),"Drink"),HarmonyPrefix]
    static void BeginSip(WaterContainerItem __instance,out double[] __state)
    {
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
        try {
            original(ml,body);
            if(batch!=null && ml>0 && !bite.rejected)
                foreach(int i in RuleBook.Fixed)sip[i]+=batch.v[i]*ml/Plugin.Rules.Serving;
        }finally{bite=previous;}
    }
    static void Apply(Body b,double[] v)
    {
        if(v[3]!=0) b.happiness+=(float)v[3];
        if(v[4]!=0) b.energy=Mathf.Clamp(b.energy+(float)v[4],0,100);
        if(v[5]!=0) b.temperature+=(float)Math.Min(v[5],Math.Max(0,Plugin.Rules.WarmLimit-b.temperature));
        if(v[7]!=0) b.sicknessAmount=Mathf.Clamp(b.sicknessAmount+(float)v[7],0,100);
    }
}
