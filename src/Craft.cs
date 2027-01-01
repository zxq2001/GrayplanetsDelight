using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GrayplanetsDelight;

internal sealed class Profile
{
    internal readonly string Key;
    internal readonly bool Denied;
    internal readonly int Difficulty,Index;
    internal Profile(Recipe recipe,JObject desc)
    {
        int i=recipe.index;
        Index=Recipes.recipes!=null && i>=0 && i<Recipes.recipes.Count && Recipes.recipes[i]==recipe ? i : -1;
        Difficulty=SharedBlueprints.OriginalDifficulty(Index,recipe.INT);
        Denied=Syrup.Denied(recipe) || recipe.isRepair || CookingPot.IsPlain(recipe) || Catalog.Blocked(desc);
        using var sha=SHA256.Create();
        desc=RecipeIdentity.Original(recipe)??desc;
        Key=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(desc.ToString(Formatting.None))));
    }
}

[HarmonyPatch]
internal static class Craft
{
    static readonly Dictionary<RecipeResult,Profile> Profiles=new();
    internal static readonly HashSet<string> Known=new();
    internal static bool Legacy;
    static bool committing;
    static Session current;
    static Dictionary<Item,Payload> undo;
    internal sealed class Session
    {
        public RecipeResult Result;
        public double Probability;
        internal CraftIngredients Inputs;
        internal PotBonus Bonus;
        public int CookingScore=60;
        public int Intelligence;
        public float Retained=1;
        internal Cooking.Ticket Ticket;
        internal bool Produced;
        public readonly Dictionary<string,Batch> Rolls=new();
        public Batch Get(string key,int mask,bool canDecay=false)
        {
            if(!Rolls.TryGetValue(key,out var value)){
                var fresh=Plugin.Rules.Roll(mask,Probability,CookingScore,Intelligence,Bonus);
                value=Plugin.Rules.Merge(fresh,Inputs,canDecay);
                Rolls[key]=value;
                Plugin.Trace($"Craft {key} p={Probability:P0} score={value?.score??0}");
            }
            return value;
        }
    }
    [HarmonyPatch(typeof(Recipes),"SetUpRecipes"),HarmonyPostfix,HarmonyPriority(Priority.Last),HarmonyAfter("net.cucorelib","CasualtiesMP")]
    static void Setup()
    {
        CookingPot.RefreshLabel();
        Syrup.Setup();
        Profiles.Clear(); Known.Clear(); Legacy=false;
        var export=new JArray();
        SharedBlueprints.Refresh();
        foreach(Recipe recipe in Recipes.recipes){
            if(recipe?.result==null)continue;
            try{
                Desserts.ConfigureRecipe(recipe);
                var desc=Catalog.Describe(recipe);
                Profiles[recipe.result]=new Profile(recipe,desc);
                if(Plugin.Export.Value) export.Add(desc);
            }catch(Exception e){Plugin.Log.LogWarning("Skipped recipe "+recipe.result.id+" "+e.Message);}
        }
        if(Plugin.Export.Value)
            try {File.WriteAllText(Path.Combine(Plugin.Folder,"Recipes.export.json"),export.ToString());}
            catch(Exception e){Plugin.Log.LogWarning(e.Message);}
    }
    internal static void Learn(int index,bool fromSync=false)
    {
        if(Recipes.recipes==null || index<0 || index>=Recipes.recipes.Count)return;
        var r=Recipes.recipes[index];
        // Together's full sync includes every zero-INT recipe after loading a save.
        // Only an actual paper use can confirm a blueprint for a naturally free recipe.
        if(r?.result!=null && Profiles.TryGetValue(r.result,out var p) && (!fromSync || p.Difficulty>0))
            Known.Add(p.Key);
    }
    [HarmonyPatch(typeof(Recipe),"TryMake"),HarmonyPrefix,HarmonyPriority(Priority.First)]
    static void RegisterRecipe(Recipe __instance) => Register(__instance);
    internal static void Register(Recipe r)
    {
        if(r?.result!=null && !Profiles.ContainsKey(r.result))
            try {Profiles[r.result]=new Profile(r,Catalog.Describe(r));}
            catch(Exception e){Plugin.Log.LogWarning(e.Message);}
    }
    // Learning is per recipe, distinct from having crafted it or meeting its INT.
    static bool Learned(Profile p,int requirement)=>requirement==0 &&
        (Known.Contains(p.Key) || p.Difficulty>0 && (Legacy || SharedBlueprints.Unlocked(p.Index)));
    internal static bool HasBlueprint(Recipe r)
    {
        if(r?.result==null || r.INT!=0)return false;
        return Profiles.TryGetValue(r.result,out var p) && Learned(p,r.INT);
    }
    internal static string[] SavedBlueprints()
    {
        if((Legacy || SharedBlueprints.Active) && Recipes.recipes!=null)
            foreach(var r in Recipes.recipes)
                if(r?.result!=null && Profiles.TryGetValue(r.result,out var p) && Learned(p,r.INT))
                    Known.Add(p.Key);
        return Known.ToArray();
    }
    internal static void Start(RecipeResult result,int requirement,Body body,out Session previous,CraftIngredients inputs=null)
    {
        previous=current; current=null;
        if(Online.Client || !body || result==null || !Profiles.TryGetValue(result,out var p) || p.Denied)return;
        bool learned=Learned(p,requirement);
        if(learned)Known.Add(p.Key);
        int score=Cooking.ScoreFor(result,body);
        var ticket=Cooking.Remote??Cooking.Local;
        var bonus=PotBonus.ForCraft(result,body,inputs,ticket);
        current=new Session{Result=result,Inputs=inputs,Bonus=bonus,CookingScore=score,Intelligence=body.skills.INT,
            Probability=Plugin.Rules.Chance(body.skills.INT,p.Difficulty,learned,score,bonus)};
        if(ticket!=null && ticket.Body==body && ticket.Recipe.result==result){
            current.Ticket=ticket;
            ticket.SpawnAttempts++;
            if(ticket.Spilled){
                var rules=AccidentSettings.Local;
                current.Retained=1-Mathf.Lerp(rules.MinLoss,rules.MaxLoss,(float)spillRandom.NextDouble());
            }
        }
        if(score!=60) Plugin.Trace($"Cooking {result.id} score={score} chance={current.Probability:P2}");
    }
    [HarmonyPatch(typeof(RecipeResult),"SpawnResult"),HarmonyPrefix,HarmonyPriority(Priority.First),HarmonyBefore("net.cucorelib")]
    static void Begin(RecipeResult __instance,int __0,out Session __state) =>
        Start(__instance,__0,PlayerCamera.main?.body,out __state,IngredientCapture.Local?.Recipe.result==__instance?IngredientCapture.Local:null);
    static void BeginMP(int __0,RecipeResult __1,Body __2,out Session __state) => Start(__1,__0,__2,out __state,IngredientCapture.Host);
    [HarmonyPatch(typeof(RecipeResult),"SpawnResult"),HarmonyPostfix]
    static void Spawned(bool __runOriginal)
    {
        if(__runOriginal && current?.Ticket!=null && !current.Produced)
            Cooking.Notify(current.Ticket,"craft.empty");
    }
    internal static void LiquidAdded(string id)
    {
        if(current!=null && current.Result.isLiquid && current.Result.id==id)current.Produced=true;
    }
    [HarmonyPatch(typeof(RecipeResult),"SpawnResult"),HarmonyFinalizer]
    internal static void End(Session __state) => current=__state;

    // Only intercept result creation. A pickup outside the short spawn scope is never graded.
    [HarmonyPatch(typeof(Body),"AutoPickUpItem"),HarmonyPrefix,HarmonyPriority(Priority.First)]
    internal static void Pick(Item __0)
    {
        var s=current;
        if(s==null || s.Result.isLiquid || !__0 || s.Result.id!=__0.id)return;
        s.Produced=true;
        if(__0.TryGetComponent<WaterContainerItem>(out var bottle)){
            if(s.Result.dontDrainResultLiquid && bottle.stack!=null)
                foreach(var row in bottle.stack)
                    if(row.amount>0 && Catalog.Liquids.TryGetValue(row.liquidId,out var m))
                        Quality.SetLiquid(__0,row.liquidId,s.Get("L:"+row.liquidId,m));
        } else if(Catalog.Items.TryGetValue(__0.id,out var mask)){
            if(__0.Stats.rotSpeed<=0)mask &= ~4;
            Quality.SetSolid(__0,s.Get("I:"+__0.id,mask,__0.Stats.rotSpeed>0));
        }
    }
    internal static Batch Incoming(string id)
    {
        var s=current;
        return s!=null && s.Result.isLiquid && s.Result.id==id && Catalog.Liquids.TryGetValue(id,out var m)
            ? s.Get("L:"+id,m) : null;
    }
    static readonly System.Random spillRandom=new();
    // Both game versions multiply resultCondition by the native yield before
    // checking capacity and before filling either bottle. Never change the recipe.
    internal static float Yield(float amount)
    {
        if(current==null || current.Retained>=1)return amount;
        return Math.Min(amount,current.Result.resultCondition*current.Retained);
    }
    // Redirect only the old-bottle candidate check. The actual AddLiquid still sees normal capacity.
    static float Available(WaterContainerItem w)
    {
        if(w.GetComponent<Item>().id==Desserts.Machine)return -1;
        float space=w.SpaceLeft;
        if(!Plugin.Protect.Value || Online.Client || w.stack.Count!=1)return space;
        string id=w.stack[0].liquidId;
        var old=Quality.Liquid(w.GetComponent<Item>(),id);
        var src=Incoming(id);
        bool protectOld=old!=null && Plugin.Rules.Rank(Plugin.Rules.Rate(old.v))>=5;
        bool protectNew=src!=null && Plugin.Rules.Rank(src)>=5;
        if((protectOld || protectNew) && !(old!=null && src!=null && old.v.SequenceEqual(src.v)))return -1f;
        return space;
    }
    [HarmonyPatch(typeof(RecipeResult),"SpawnResult"),HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Protect(IEnumerable<CodeInstruction> instructions)
    {
        var target=AccessTools.PropertyGetter(typeof(WaterContainerItem),"SpaceLeft");
        int n=0,adjusted=0,look=0;
        var field=AccessTools.Field(typeof(RecipeResult),"resultCondition");
        foreach(var c in instructions){
            if(c.LoadsField(field))look=4;
            if(c.Calls(target)){ c.opcode=OpCodes.Call;c.operand=AccessTools.Method(typeof(Craft),nameof(Available));n++; }
            yield return c;
            if(look>0 && --look>0 && c.opcode==OpCodes.Mul){
                yield return CodeInstruction.Call(typeof(Craft),nameof(Yield));
                adjusted++;look=0;
            }
        }
        if(adjusted<3)Plugin.Log.LogWarning("Unexpected yield count "+adjusted);
        if(n!=1)Plugin.Log.LogWarning("Unexpected bottle check count "+n);
    }

    // Together can undo a spawned result if spending ingredients failed.
    internal static void BeforeChange(Item it)
    {
        if(committing && undo!=null && !undo.ContainsKey(it))undo[it]=Quality.Get(it)?.Clone();
    }
    // Together may refill an existing bottle before the host spends ingredients.
    // Its failed-spawn cleanup discards new objects, not the contents of that bottle.
    static readonly Dictionary<WaterContainerItem,List<LiquidStack>> fills=new();
    [HarmonyPatch(typeof(WaterContainerItem),"AddLiquid"),HarmonyPrefix,HarmonyPriority(Priority.First),HarmonyBefore("CasualtiesMP")]
    internal static void RememberFill(WaterContainerItem __instance,string __0)
    {
        if(!committing || current?.Result.isLiquid!=true || current.Result.id!=__0 ||
            __instance.stack==null || fills.ContainsKey(__instance))return;
        fills[__instance]=__instance.stack.Select(row=>new LiquidStack(row.liquidId,row.amount)).ToList();
        BeforeChange(__instance.GetComponent<Item>());
    }
    static void Transaction(Recipe __3)
    {
        Register(__3);fills.Clear();committing=true;undo=new Dictionary<Item,Payload>();
    }
    static void Accepted() => committing=false;
    static void Finish()
    {
        IngredientCapture.Host=null;
        var restore=committing;committing=false;
        try{
            if(!restore)return;
            foreach(var pair in fills){
                if(!pair.Key)continue;
                pair.Key.stack=pair.Value;
                pair.Key.UpdateCondition();
            }
            if(undo!=null)foreach(var pair in undo)if(pair.Key)Quality.Set(pair.Key,pair.Value);
        }finally{fills.Clear();undo=null;}
    }
    internal static void Install()
    {
        HarmonyMethod Patch(string name)=>Plugin.Hook(typeof(Craft),name);
        MethodInfo M(string type,string name)=>AccessTools.Method("Together."+type+":"+name)??throw new MissingMethodException(type,name);
        Plugin.H.Patch(M("PlayerCamera_TryCraft_MultiplayerPatch","RecipeResult_SpawnResult"),
            prefix:Patch(nameof(BeginMP)),postfix:Patch(nameof(Spawned)),transpiler:Patch(nameof(Protect)),
            finalizer:Patch(nameof(End)),ilmanipulator:null);
        PotBatch.Install(M("PlayerCamera_TryCraft_MultiplayerPatch","RecipeResult_SpawnResult"));
        Plugin.H.Patch(M("CraftCommit","LiftIngredients"),prefix:Plugin.Hook(typeof(IngredientCapture),"Lift"));
        Plugin.H.Patch(M("CraftCommit","Commit"),prefix:Patch(nameof(Transaction)),finalizer:Patch(nameof(Finish)));
        Plugin.H.Patch(M("CraftCommit","AcceptRewards"),prefix:Patch(nameof(Accepted)));
        SharedBlueprints.Install(typeof(Together.CraftCommit).Assembly);
        Plugin.H.Patch(M("ItemSync","BetterUseItem"),transpiler:Plugin.Hook(typeof(Eating),nameof(Eating.Redirect)));
        Plugin.Log.LogInfo("Together craft, rollback and BetterUseItem integrated.");
    }
}
