using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

// Pot recipes preserve the real container instance. The result is still a standard
// water/fat liquid so ingredient matching, inheritance, drinking and saves work normally.
[HarmonyPatch]
internal sealed class PotBatch
{
    internal readonly string Product;
    internal WaterContainerItem Target;
    internal float Groundwater;
    internal bool Direct=>Groundwater>0;
    internal PotBatch(Recipe recipe)=>Product=recipe.result.id;

    internal static bool Vessel(RecipeItem part)=>part?.specificId==CookingPot.Id && !part.destroyItem &&
        !part.isLiquid && (part.ignoredId=="water" || part.ignoredId=="fat");
    internal static bool WaterSource(RecipeItem part)=>part?.specificId=="groundwater" &&
        part.isLiquid && part.minimumCondition==500 && part.ignoredId=="water" &&
        Recipes.recipes!=null && Recipes.recipes.Any(r=>CookingPot.IsBatch(r) && r.items.Contains(part));

    // Lower ranks are preferred. Ties preserve the game's inventory-first order.
    internal static int Rank(string product,string liquid,float amount,bool protect)
    {
        if(amount<=0)return 2;
        if(product=="water" && liquid=="groundwater" && amount>=500 && amount<=CookingPot.Capacity)return 0;
        if(liquid!=product || amount+(product=="water"?500:300)>CookingPot.Capacity)return -1;
        return protect?3:1;
    }
    internal static int Rank(Item item,string product)
    {
        if(!item || item.id!=CookingPot.Id || !item.TryGetComponent<WaterContainerItem>(out var w) ||
           w.stack==null || w.stack.Count>1)return -1;
        if(w.stack.Count==0)return 2;
        var row=w.stack[0];
        return Rank(product,row.liquidId,row.amount,Protected(item,product));
    }
    internal static bool Protected(Item item,string product)
    {
        bool enabled=Online.Client && PotBonus.Remote!=null?PotBonus.Remote.Protect:Plugin.Protect.Value;
        if(!enabled)return false;
        var old=Quality.Liquid(item,product);
        return old!=null && Plugin.Rules.Rank(Plugin.Rules.Rate(old.v))>=5;
    }
    [HarmonyPatch(typeof(RecipeItem),nameof(RecipeItem.GetMatchingItem)),HarmonyPrefix,HarmonyPriority(Priority.First)]
    static bool Select(RecipeItem __instance,List<Item> __0,List<Item> __1,ref Item __result)
    {
        bool vessel=Vessel(__instance);
        if(!vessel && !WaterSource(__instance))return true;
        Item chosen=null;
        int best=int.MaxValue;
        foreach(var item in __0){
            if(!item || item.favourited || (__1!=null && __1.Contains(item)))continue;
            int rank=Rank(item,__instance.ignoredId);
            if(!vessel && rank!=0)continue;
            if(rank<0 || rank>=best)continue;
            best=rank;chosen=item;
            if(best==0)break;
        }
        if(!vessel && !chosen)return true; // vanilla matches the external 500 mL source
        __result=chosen;
        return false;
    }
    internal static bool Valid(Recipe recipe,List<Item> rows)
    {
        if(!CookingPot.IsBatch(recipe))return true;
        if(rows==null || rows.Count!=recipe.items.Count)return false;
        int rank=Rank(rows[0],recipe.result.id);
        if(rank<0)return false;
        if(recipe.result.id=="fat")return rows[1] && rows[2] && rows[1]!=rows[2] &&
            rows[1].condition>=.2f && rows[2].condition>=.2f;
        return rows[1] && (rank==0)==(rows[0]==rows[1]) &&
            rows[1].TryGetComponent<WaterContainerItem>(out var w) && w.AmountOf("groundwater")>=500;
    }

    [HarmonyPatch(typeof(Recipe),nameof(Recipe.GetItemsForRecipe)),HarmonyPostfix,HarmonyPriority(Priority.Last)]
    static void Check(Recipe __instance,ref List<Item> __result)
    {
        if(!Valid(__instance,__result))__result=null;
    }
    static void CheckHost(Recipe __0,ref List<Item> __result)
    {
        // A stock Together request cannot encode split bottles or a tank.
        // Only the validated dessert channel may settle these recipes.
        if(DessertPlan.Handles(__0))__result=null;
        else Check(__0,ref __result);
    }

    internal void Record(RecipeItem part,Item item)
    {
        if(Vessel(part)){
            Target=item.GetComponent<WaterContainerItem>();
            if(Rank(item,Product)==0)Groundwater=Target.CurrentTotal;
        }
    }

    // Match the low-INT yield of RecipeResult.SpawnResult and Together. A complete
    // failure still spends ingredients but leaves the reusable pot in place.
    internal static float Yield(Body body,int requirement)
    {
        int delta=body.skills.INT-requirement;
        if(delta>=0 || UnityEngine.Random.value>=.5f)return 1;
        if(delta==-1)return UnityEngine.Random.Range(.2f,.9f);
        if(delta==-3){
            body.DoGoreSound();
            for(int i=5;i<=8;i+=3){
                body.limbs[i].pain+=40;
                body.limbs[i].skinHealth-=15;
                body.limbs[i].bleedAmount+=UnityEngine.Random.Range(2f,5f);
            }
        }
        return 0;
    }

    internal bool Pour(Body body,int requirement,RecipeResult result)
    {
        if(!Target || Target.GetComponent<Item>().id!=CookingPot.Id || result.id!=Product)return false;
        if(Direct){
            if(Target.stack.Count!=1 || Target.stack[0].liquidId!="groundwater" ||
               Target.CurrentTotal!=Groundwater)return false;
            Craft.RememberFill(Target,Product);
            Target.DrainAll();
        }else if(Target.SpaceLeft<result.resultCondition || Target.stack.Any(x=>x.liquidId!=Product))return false;
        float amount=(Direct?Groundwater:result.resultCondition)*Yield(body,requirement);
        if(amount==0){
            if(PlayerCamera.main && PlayerCamera.main.body==body)PlayerCamera.main.DoAlert(L.T("craft.empty"),false);
            else if(Plugin.Together)KitchenNetwork.SendFailure(body);
            return true;
        }
        return Mathf.Abs(Target.AddLiquid(Product,amount)-amount)<.001f;
    }

    // CraftSpawn is internal to Together. Close the prefix over its actual return type
    // to avoid boxing a by-ref struct or inventing a network entity for the ground pot.
    static MethodInfo none,fail;
    static bool SpawnHost<T>(int __0,RecipeResult __1,Body __2,ref T __result)
    {
        var inputs=IngredientCapture.Host;
        if(inputs?.Pot==null || inputs.Recipe.result!=__1)return true;
        bool success=false;
        try{success=inputs.Pot.Pour(__2,__0,__1);}
        catch(Exception ex){Plugin.Log.LogWarning("Pot fill failed: "+ex);}
        __result=(T)(success?none.Invoke(null,null):fail.Invoke(null,new object[]{null}));
        return false;
    }
    internal static void Install(MethodInfo spawn)
    {
        var type=spawn.ReturnType;
        none=AccessTools.Method(type,"None")??throw new MissingMethodException(type.Name,"None");
        fail=AccessTools.Method(type,"Fail")??throw new MissingMethodException(type.Name,"Fail");
        var prefix=AccessTools.Method(typeof(PotBatch),nameof(SpawnHost)).MakeGenericMethod(type);
        Plugin.H.Patch(spawn,prefix:new HarmonyMethod(prefix){priority=Priority.Low});
        Plugin.H.Patch(AccessTools.Method(spawn.DeclaringType,"CheckIfTheseItemsAreEnoughForTheRecipe"),
            postfix:Plugin.Hook(typeof(PotBatch),nameof(CheckHost),Priority.Last));
    }

    [HarmonyPatch(typeof(RecipeResult),nameof(RecipeResult.SpawnResult)),HarmonyPrefix,HarmonyPriority(Priority.Low)]
    static bool Spawn(RecipeResult __instance,int __0)
    {
        var inputs=IngredientCapture.Local;
        if(inputs?.Pot==null || inputs.Recipe.result!=__instance)return true;
        if(!inputs.Pot.Pour(PlayerCamera.main.body,__0,__instance))
            PlayerCamera.main.DoAlert(L.T("pot.unavailable"),false);
        return false;
    }
}
