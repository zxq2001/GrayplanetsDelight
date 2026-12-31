using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

[HarmonyPatch]
internal static class Cooking
{
    internal sealed class Ticket
    {
        internal readonly Body Body;
        internal readonly Recipe Recipe;
        internal readonly int Score;
        internal readonly Accident Kind;
        internal readonly long GameId;
        internal DessertOrder Order;
        internal int Portions=2; // half-portion units
        internal int Completed;
        internal System.Collections.Generic.List<string> Reductions;
        internal int SpawnAttempts;
        internal bool Notified;
        internal bool Spilled=>KitchenInjury.Spill(Kind);
        internal Ticket(Body body,Recipe recipe,int score,Accident kind=Accident.None,long id=0){
            Body=body;Recipe=recipe;Score=score;Kind=kind;GameId=id;
        }
    }
    internal static Ticket Local;
    internal static Ticket Remote;
    static FieldInfo planField,amountField;
    static PlayerCamera waiting;
    static Recipe waitingRecipe;
    static Body waitingBody;
    static float deadline;
    static int waitingAmount;
    internal static int Amount=>amountField?.GetValue(null) is int n?n:1;
    internal static void PollWaiting()
    {
        var cam=waiting;
        if(!cam)return;
        var recipe=waitingRecipe;
        bool valid=Online.Client && cam==PlayerCamera.main && cam.body && cam.body==waitingBody &&
            cam.body.conscious && cam.craftingPanel.activeSelf && Application.isFocused &&
            !cam.tradeMenu.activeSelf && !cam.woundView.activeSelf && Amount==waitingAmount &&
            Recipes.recipes!=null && cam.selectedRecipe>=0 && cam.selectedRecipe<Recipes.recipes.Count &&
            Recipes.recipes[cam.selectedRecipe]==recipe && MinigameBase.main && !MinigameBase.main.currentMinigame;
        bool timeout=Time.realtimeSinceStartup>=deadline;
        if(valid && !timeout && !KitchenNetwork.Ready(waitingBody))return;
        waiting=null;waitingBody=null;waitingRecipe=null;
        if(!valid)return;
        if(timeout)cam.DoAlert(L.T("network.timeout"));
        else cam.TryCraft(); // Rebuild QoL's plan and validate the current inventory.
    }
    static readonly ConditionalWeakTable<object,Ticket> batches=new();
    internal static bool Enabled(Recipe r)
    {
        var a=r?.result;
        if(!Plugin.CookingGames.Value || a==null || r.isRepair)return false;
        if(a.isLiquid && (a.id=="water" || a.id=="fat"))
            return CookingPot.IsBatch(r) && Catalog.Liquids.ContainsKey(a.id) && !Catalog.Blocked(Catalog.Describe(r));
        if(Desserts.Product(a.id))return Desserts.IsRecipe(r) && (Desserts.IsBowl(a.id)?Catalog.Liquids.ContainsKey(Desserts.Slush(a.id)):Catalog.Items.ContainsKey(a.id))
            && !Catalog.Blocked(Catalog.Describe(r));
        if(!a.isLiquid && a.id=="bowlofcereal")
            return a.dontDrainResultLiquid && Catalog.Liquids.ContainsKey("cereal") && !Catalog.Blocked(Catalog.Describe(r));
        if(a.isLiquid ? (a.id!="soup" && a.id!="producejuice" && a.id!="refinedjuice") || !Catalog.Liquids.ContainsKey(a.id)
                      : (a.id!="pancake" && a.id!="foliagemeal" && a.id!="pemmican" && a.id!="bread" && a.id!="nutrientbar" && a.id!="burger" && a.id!="cookedanimalflesh") || !Catalog.Items.ContainsKey(a.id))return false;
        return !Syrup.Denied(r) && !Catalog.Blocked(Catalog.Describe(r));
    }
    [HarmonyPatch(typeof(MinigameBase),nameof(MinigameBase.GetMousePos)),HarmonyPostfix]
    static void ClampCookingTarget(MinigameBase __instance,ref Vector2 __result)
    {
        if(__instance.currentMinigame is ZzzCookingMinigame kitchen)
            __result=kitchen.LimitTarget(__result);
    }
    internal static int ScoreFor(RecipeResult result,Body body)
    {
        var t=Remote??Local;
        return t!=null && t.Body==body && t.Recipe.result==result?t.Score:60;
    }
    // Let QoL validate its plan first, including ingredients prepared by intermediate recipes.
    internal static void InstallQoL()
    {
        var runner=AccessTools.TypeByName("QoL_Unknown.CraftRunner");
        if(runner==null)return;
        planField=AccessTools.Field(runner,"mpPlan");
        var module=AccessTools.TypeByName("QoL_Unknown.CraftingModule");
        if(module!=null)amountField=AccessTools.Field(module,"selectedAmount");
        var run=AccessTools.Method(runner,"Run");
        if(run!=null)Plugin.H.Patch(run,prefix:Plugin.Hook(typeof(Cooking),nameof(Bulk)),
            postfix:Plugin.Hook(typeof(Cooking),nameof(BulkResult)));
    }
    static void BulkResult(object __1,bool __result)
    {
        if(!__result && Local!=null && __1!=null &&
           AccessTools.Field(__1.GetType(),"FinalRecipe")?.GetValue(__1)==Local.Recipe)
            Missing(Local);
    }

    // Stock TryMake returns void. An actual call that never reached SpawnResult
    // failed validation before spending. Avoid inferring success from held items.
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.TryMake)),HarmonyPrefix]
    static void BeforeMake(out int __state)=>__state=Local?.SpawnAttempts??-1;

    [HarmonyPatch(typeof(Recipe),nameof(Recipe.TryMake)),HarmonyPostfix]
    static void AfterMake(Recipe __instance,int __state,bool __runOriginal)
    {
        if(__runOriginal && Local!=null && __instance==Local.Recipe && Local.SpawnAttempts==__state)
            Missing(Local);
    }
    static void Missing(Ticket ticket)
    {
        if(ticket.Notified || !PlayerCamera.main || PlayerCamera.main.body!=ticket.Body)return;
        string message="craft.failed";
        try{
            // Same matching rules as the recipe panel, including nearby items and QoL.
            var r=ticket.Recipe;
            var matches=r.GetItemsForRecipeThorough();
            if(matches!=null && matches.Count==r.items.Count){
                for(int i=0;i<matches.Count;i++){
                    if(matches[i])continue;
                    message="craft.missing";
                    if(r.items[i].quality?.id=="heatsource"){
                        message="craft.noHeat";
                        break;
                    }
                }
            }
        }catch(Exception e){Plugin.Trace("Could not identify missing ingredient: "+e.Message);}
        Notify(ticket,message);
    }
    internal static void Notify(Ticket ticket,string key)
    {
        if(ticket.Notified)return;
        ticket.Notified=true;
        // A missing UI or a disconnected peer must never break recipe settlement.
        try{
            if(ticket==Remote)KitchenNetwork.SendFailure(ticket.Body);
            else if(PlayerCamera.main && PlayerCamera.main.body==ticket.Body)
                PlayerCamera.main.DoAlert(L.T(key),false);
        }catch(Exception e){Plugin.Log.LogWarning("Cooking alert unavailable: "+e.Message);}
    }
    static bool Bulk(PlayerCamera __0,object __1,ref bool __result)
    {
        if(Local!=null || __1==null || !Plugin.CookingGames.Value)return true;
        var plan=__1.GetType();
        if(!(AccessTools.Field(plan,"CanCraft")?.GetValue(__1) is true) ||
            !(AccessTools.Field(plan,"FinalRecipe")?.GetValue(__1) is Recipe r) || !Enabled(r))return true;
        __result=Launch(__0,r);
        return false;
    }
    // HarmonyX may still run other prefixes after a handled click. Intercept the
    // vanilla fallback last and guard Together's actual dispatch separately.
    [HarmonyPatch(typeof(PlayerCamera),nameof(PlayerCamera.TryCraft)),HarmonyPrefix,
     HarmonyPriority(Priority.Last),HarmonyAfter("org.bepinex.plugins.qol.bulkcrafting","CasualtiesMP")]
    static bool Click(PlayerCamera __instance,bool __runOriginal)=>__runOriginal && Direct(__instance);
    internal static bool NetworkClick(PlayerCamera __0,bool __runOriginal)=>__runOriginal && Direct(__0);
    static bool Direct(PlayerCamera __instance)
    {
        if(Local!=null || !__instance)return true;
        var i=__instance.selectedRecipe;
        if(Recipes.recipes==null || i<0 || i>=Recipes.recipes.Count)return true;
        var r=Recipes.recipes[i];
        if(DessertPlan.Handles(r)){
            var order=DessertOrder.BuildOrder(__instance.body,r,DessertOrder.Count(__instance));
            if(order==null || !DessertOrder.CanAttempt(__instance.body,r)){
                __instance.PlayUISound(PlayerCamera.UISoundType.Deny,1f);
                return false;
            }
            if(!Enabled(r))DessertOrder.Finish(__instance,new Ticket(__instance.body,r,60){Order=order});
            else Launch(__instance,r,order);
            return false;
        }
        if(!Enabled(r) || r.GetItemsForRecipe()==null)return true;
        Launch(__instance,r);
        return false;
    }
    internal static bool Launch(PlayerCamera cam,Recipe recipe,DessertOrder order=null)
    {
        var g=MinigameBase.main;
        if(!g || g.currentMinigame || !cam || cam!=PlayerCamera.main || !cam.body || !cam.body.conscious ||
           cam.selectedRecipe<0 || cam.selectedRecipe>=Recipes.recipes.Count || Recipes.recipes[cam.selectedRecipe]!=recipe)return false;
        if(Online.Client && !KitchenNetwork.Ready(cam.body)){
            if(waiting!=cam || waitingBody!=cam.body || waitingRecipe!=recipe || waitingAmount!=Amount){
                waiting=cam;waitingRecipe=recipe;waitingBody=cam.body;waitingAmount=Amount;
                deadline=Time.realtimeSinceStartup+4;
                cam.DoAlert(L.T("network.wait"));
            }
            return true;
        }
        waiting=null;waitingBody=null;waitingRecipe=null;
        var cook=new ZzzCookingMinigame(cam,recipe){Order=order};
        try{
            // Local activity. Together.StartMinigame would open an unrelated shared medical session.
            BitePose.Interrupt(cam.body);
            g.currentMinigame=cook;
            cook.Start();
            return true;
        }catch(Exception ex){
            Plugin.Log.LogError("Kitchen could not open: "+ex);
            g.EndMinigame();
            return false;
        }
    }
    [HarmonyPatch(typeof(PlayerCamera),nameof(PlayerCamera.OpenCraftScreen)),HarmonyPrefix]
    static bool Panel()=>!MinigameBase.main || !(MinigameBase.main.currentMinigame is ZzzCookingMinigame);

    [HarmonyPatch(typeof(MinigameBase),nameof(MinigameBase.EndMinigame)),HarmonyPrefix,
     HarmonyPriority(Priority.Last),HarmonyAfter("CasualtiesMP")]
    static bool Exit(MinigameBase __instance)
    {
        if(!(__instance.currentMinigame is ZzzCookingMinigame c))return true;
        __instance.currentMinigame=null;
        c.Close();
        return false;
    }
    internal static void Submit(PlayerCamera cam,Ticket ticket)
    {
        if(ticket.Order!=null){DessertOrder.Finish(cam,ticket);return;}
        Local=ticket;
        try{
            cam.TryCraft();
            // The first network step runs inline. Later steps run in the plan's coroutine.
            if(planField?.GetValue(null) is object plan &&
               AccessTools.Field(plan.GetType(),"FinalRecipe")?.GetValue(plan)==ticket.Recipe &&
               !batches.TryGetValue(plan,out _))batches.Add(plan,ticket);
        }finally{Local=null;}
    }
    internal static void EnterStep(Recipe __1,out Ticket __state)
    {
        __state=Local;
        if(planField?.GetValue(null) is object plan && batches.TryGetValue(plan,out var ticket) &&
           ticket.Recipe==__1 && PlayerCamera.main?.body==ticket.Body)Local=ticket;
    }
    internal static void LeaveStep(Ticket __state)=>Local=__state;
}
