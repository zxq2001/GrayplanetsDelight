using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GrayplanetsDelight;

// Keep extra data in the record being serialized, not a sidecar indexed by a volatile container order.
// Together 5.5.9 and QoL client snapshots both use these records, sometimes without CUCoreLib item restore.
internal sealed class FoodRecord : SavedItem
{
    [JsonProperty(NullValueHandling=NullValueHandling.Ignore)]
    public JToken zxqFood;
}
internal sealed class RunRecord : SaveInfo
{
    public string[] zxqFoodBlueprints=Craft.SavedBlueprints();
}

[HarmonyPatch]
internal static class Storage
{
    // The loader assigns condition before restoring component fields (including the liquid stack).
    static readonly List<WaterContainerItem> bottles=new();
    [HarmonyPatch(typeof(SaveSystem),"TryLoadGame"),HarmonyFinalizer]
    static void AfterComponents()
    {
        foreach(var w in bottles)if(w)LiquidFlow.Prune(w);
        bottles.Clear();
    }
    internal static JToken Capture(Item item)
    {
        var data=Quality.Get(item);
        return data==null?null:JObject.FromObject(data);
    }
    static void Bind(FoodRecord record,Item item)
    {
        record.id=item.id;
        record.zxqFood=Capture(item);
    }
    static void Restore(Item item,JToken data,bool strict)
    {
        if(!item || data==null || data.Type!=JTokenType.Object)return;
        try {
            var p=data.ToObject<Payload>();
            if(p!=null && p.Valid(item,strict)){
                Quality.Set(item,p);
                if(p.drinks!=null)bottles.Add(item.GetComponent<WaterContainerItem>());
            }
            else Plugin.Log.LogWarning("Ignored invalid food data for "+item.id);
        }catch(Exception e){Plugin.Log.LogWarning("Ignored unreadable quality: "+e.Message);}
    }
    [HarmonyPatch(typeof(SaveSystem),"SaveGame"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Save(IEnumerable<CodeInstruction> instructions)
    {
        var codes=instructions.ToList();
        var itemId=AccessTools.Field(typeof(Item),"id");
        var savedId=AccessTools.Field(typeof(SavedItem),"id");
        int rows=0,ctors=0;
        for(int i=0;i<codes.Count;i++){
            var c=codes[i];
            if(c.opcode==OpCodes.Newobj && c.operand is ConstructorInfo ctor){
                if(ctor.DeclaringType==typeof(SavedItem)){c.operand=AccessTools.Constructor(typeof(FoodRecord));ctors++;}
                if(ctor.DeclaringType==typeof(SaveInfo))c.operand=AccessTools.Constructor(typeof(RunRecord));
            }
            if(i+1<codes.Count && c.LoadsField(itemId) && codes[i+1].StoresField(savedId)){
                c.opcode=OpCodes.Call;c.operand=AccessTools.Method(typeof(Storage),nameof(Bind));
                codes[i+1].opcode=OpCodes.Nop;codes[i+1].operand=null;
                rows++;
            }
        }
        if(rows!=ctors || rows==0)throw new InvalidOperationException("Save item signature changed");
        Plugin.Log.LogInfo("Item record persistence enabled, save branches="+rows);
        return codes;
    }
    static SavedItem[] Read(JToken items)
    {
        if(items.Root is JObject root && root["zxqFoodBlueprints"] is JArray a){
            Craft.Legacy=false;
            foreach(var key in a.Where(t=>t.Type==JTokenType.String).Values<string>())if(key?.Length==44)Craft.Known.Add(key);
        } else Craft.Legacy=Plugin.Infer.Value;
        return items.ToObject<FoodRecord[]>();
    }
    static SavedItem[] ReadSnapshot(JToken items)=>items.ToObject<FoodRecord[]>();
    static void Apply(Item item,SavedItem record)
    {
        item.condition=record.condition;
        Restore(item,(record as FoodRecord)?.zxqFood,false);
    }
    static void ApplySnapshot(Item item,SavedItem record)
    {
        item.condition=record.condition;
        Restore(item,(record as FoodRecord)?.zxqFood,true);
    }

    [HarmonyPatch(typeof(SaveSystem),"TryLoadGame"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Load(IEnumerable<CodeInstruction> instructions)=>LoadRows(instructions,false);
    static IEnumerable<CodeInstruction> Snapshot(IEnumerable<CodeInstruction> instructions)=>LoadRows(instructions,true);
    static IEnumerable<CodeInstruction> LoadRows(IEnumerable<CodeInstruction> instructions,bool snapshot)
    {
        var codes=instructions.ToList();
        int read=0,loaded=0;
        for(int i=0;i<codes.Count;i++){
            var c=codes[i];
            if(c.operand is MethodInfo m && m.DeclaringType==typeof(JToken) && m.Name=="ToObject" &&
                m.ReturnType==typeof(SavedItem[]) && m.GetParameters().Length==0){
                c.opcode=OpCodes.Call;c.operand=AccessTools.Method(typeof(Storage),snapshot?nameof(ReadSnapshot):nameof(Read));
                read++;
            }
            if(i+1<codes.Count && c.LoadsField(AccessTools.Field(typeof(SavedItem),"condition")) &&
                codes[i+1].StoresField(AccessTools.Field(typeof(Item),"condition"))){
                c.opcode=OpCodes.Call;c.operand=AccessTools.Method(typeof(Storage),snapshot?nameof(ApplySnapshot):nameof(Apply));
                codes[i+1].opcode=OpCodes.Nop;codes[i+1].operand=null;
                loaded++;
            }
        }
        if(read!=1 || loaded!=1)throw new InvalidOperationException($"Unexpected load signature {read}/{loaded}");
        return codes;
    }
    static void DeepCapture(Item __0,JObject __result)
    {
        if(__result!=null && Capture(__0) is JToken t)__result["zxqFood"]=t;
    }
    static void DeepRestore(JObject __0,Item __result)
    {
        int start=bottles.Count;
        Restore(__result,__0?["zxqFood"],false);
        if(bottles.Count>start){LiquidFlow.Prune(bottles[start]);bottles.RemoveAt(start);}
    }

    internal static void Install()
    {
        var q=AccessTools.TypeByName("QoL_Unknown.InDepthSaveObjects");
        if(q==null)return;
        HarmonyMethod Patch(string name)=>Plugin.Hook(typeof(Storage),name);
        Plugin.H.Patch(AccessTools.Method(q,"CaptureItem"),postfix:Patch(nameof(DeepCapture)));
        Plugin.H.Patch(AccessTools.Method(q,"SpawnItem"),postfix:Patch(nameof(DeepRestore)));
        Plugin.H.Patch(AccessTools.Method("QoL_Unknown.MultiplayerSaveBundle:ApplySavedItems"),
            transpiler:Patch(nameof(Snapshot)),finalizer:Patch(nameof(AfterComponents)));
        Plugin.Log.LogInfo("QoL world records and inventory snapshot hooks enabled.");
    }
}
