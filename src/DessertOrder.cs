using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static GrayplanetsDelight.Desserts;
namespace GrayplanetsDelight;

// Keep actual items and per-component allocations from the start of the minigame.
// Never silently substitute somebody else's container when the game finishes.
[HarmonyPatch]
internal sealed class DessertOrder
{
    internal readonly List<DessertPlan> Plans=new();
    internal static Func<Cooking.Ticket,bool> Relay;
    internal static Action<Body,Recipe> Reward;
    internal static bool CanAttempt(Body body,Recipe recipe)=>body && body.conscious &&
        (recipe.specialKnown || body.skills.INT>=recipe.INT-3);
    internal static int Count(PlayerCamera cam)
    {
        if(amountIndex!=null && (int)amountIndex.GetValue(null)!=cam.selectedRecipe)return 1;
        return Mathf.Clamp(Cooking.Amount,1,99);
    }
    internal static DessertOrder BuildOrder(Body body,Recipe recipe,int count,Pantry inventory=null)
    {
        if(!body||!DessertPlan.Handles(recipe)||count<1||count>99)return null;
        var order=new DessertOrder();
        var p=inventory??Pantry.Nearby(body);
        for(int n=0;n<count;n++){
            var plan=p.Plan(recipe);
            if(!plan.Ready)return null;
            order.Plans.Add(plan);
        }
        return order;
    }
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.GetItemsForRecipe)),HarmonyPrefix,HarmonyPriority(Priority.High),HarmonyAfter("CasualtiesMP")]
    static bool Match(Recipe __instance,ref List<Item> __result)
    {
        if(!DessertPlan.Handles(__instance)||!PlayerCamera.main||!PlayerCamera.main.body)return true;
        var plan=Pantry.Nearby(PlayerCamera.main.body).Plan(__instance);
        __result=plan.Ready?plan.Slots:null;
        return false;
    }
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.GetItemsForRecipeThorough)),HarmonyPrefix,HarmonyPriority(Priority.High),HarmonyAfter("CasualtiesMP")]
    static bool Inspect(Recipe __instance,ref List<Item> __result)
    {
        if(!DessertPlan.Handles(__instance)||!PlayerCamera.main||!PlayerCamera.main.body)return true;
        __result=Pantry.Nearby(PlayerCamera.main.body).Plan(__instance).Slots;
        return false;
    }
    [HarmonyPatch(typeof(PlayerCamera),nameof(PlayerCamera.IngredientTextForRecipe)),HarmonyPostfix,HarmonyPriority(Priority.Last)]
    static void BatteryRequirement(Recipe __0,List<Item> __1,ref string __result)
    {
        if(!Desserts.IsRecipe(__0)||!PlayerCamera.main||!PlayerCamera.main.body)return;
        // Adjust the stock condition line only. A small cell holds half the energy.
        var machine=(__1??__0.GetItemsForRecipeThorough()).FirstOrDefault();
        if(!machine)machine=Freezer.Reach(PlayerCamera.main.body).FirstOrDefault(i=>i&&i.id==Machine&&!i.favourited&&i.battery&&i.battery.hasBattery);
        if(!machine||!machine.battery||!machine.battery.hasBattery||machine.battery.maxCharge<=0||machine.battery.maxCharge==100)return;
        string template=Locale.GetOther("craftcondition");
        string Line(float percent)=>template.Replace("<>",percent.ToString("0.#"));
        float cost=ChargeCost(__0.result.id);
        __result=__result.Replace(Line(cost),Line(cost*100/machine.battery.maxCharge));
    }
    [HarmonyPatch(typeof(Recipe),nameof(Recipe.TryMake)),HarmonyPrefix,HarmonyPriority(950)]
    static bool Make(Recipe __instance,bool __runOriginal)
    {
        if(!__runOriginal||!DessertPlan.Handles(__instance))return __runOriginal;
        var cam=PlayerCamera.main;
        if(!cam||!cam.body)return false;
        var order=BuildOrder(cam.body,__instance,1);
        if(order!=null)Finish(cam,new Cooking.Ticket(cam.body,__instance,60){Order=order});
        else cam.PlayUISound(PlayerCamera.UISoundType.Deny,1f);
        return false;
    }
    internal static void Finish(PlayerCamera cam,Cooking.Ticket ticket)
    {
        if(Online.Client){
            if(Relay?.Invoke(ticket)!=true)cam.DoAlert(L.T("network.timeout"),false);
            return;
        }
        Report(cam,ticket.Order.Commit(ticket));
        if(cam.craftingPanel && cam.craftingPanel.activeSelf)cam.RefreshRecipeList();
    }
    internal static void Report(PlayerCamera cam,string notice)
    {
        if(!cam||notice==null)return;
        // A reserved ingredient may also disappear while the game is open.
        if(notice=="cold.invalid")cam.PlayUISound(PlayerCamera.UISoundType.Deny,1f);
        else cam.DoAlert(Describe(notice),false);
    }
    // Keep language selection on the receiving player. Only affected portions
    // are listed, with their final percentages after the operation's ceiling.
    internal static string Describe(string notice)=>notice.StartsWith("cold.risk|",StringComparison.Ordinal)
        ?L.F("cold.risk",notice.Substring(10)):L.T(notice);
    internal string Commit(Cooking.Ticket ticket)
    {
        var body=ticket.Body;
        if(Online.Client||!CanAttempt(body,ticket.Recipe))return "cold.invalid";
        string notice=null;
        foreach(var plan in Plans){
            var available=Freezer.Reach(body);
            if(!body.conscious||plan.Recipe!=ticket.Recipe)return "cold.invalid";
            if(plan.Bake){
                var batter=plan.Prepared.Batter;
                if(!CanAttempt(body,batter.Recipe)||!plan.CanBake(available)||
                    !CraftOne(new Cooking.Ticket(body,batter.Recipe,60),batter,out plan.Prepared.Result))return "cold.invalid";
                // A risky craft may legitimately produce nothing. No cone has been spent.
                if(!plan.Prepared.Result)return "craft.empty";
            }
            // Prepared output belongs to this very order. Ground physics may not
            // expose its collider until the next tick if the hands were full.
            if(!plan.Bind())return "cold.invalid";
            if(plan.Prepared!=null)available.Add(plan.Wrapper);
            if(!plan.Reachable(available))return "cold.invalid";
            if(!CraftOne(ticket,plan,out var output))return "cold.invalid";
            ticket.Completed++;
            float ceiling=IsCone(ticket.Recipe.result.id)?ticket.Portions*.5f:1;
            float produced=output?output.condition:0;
            if(ceiling==0)notice="cold.waste";
            else if(produced+.0001f<ceiling && Product(ticket.Recipe.result.id)){
                ticket.Reductions??=new();
                ticket.Reductions.Add($"#{ticket.Completed} {produced*100:0.#}%");
                notice="cold.risk|"+string.Join("  ",ticket.Reductions);
            }else if(!output)notice="craft.empty";
        }
        return notice;
    }

    sealed class Backup
    {
        readonly Item item;
        readonly float condition;
        readonly Payload data;
        readonly WaterContainerItem vessel;
        readonly List<LiquidStack> liquids;
        internal Backup(Item i){
            item=i;condition=i.condition;data=Quality.Get(i)?.Clone();
            vessel=i.GetComponent<WaterContainerItem>();
            if(vessel)liquids=vessel.stack.Select(r=>new LiquidStack(r.liquidId,r.amount)).ToList();
        }
        internal void Restore(){
            if(!item)return;
            if(vessel){vessel.stack=liquids;vessel.UpdateCondition();}
            item.condition=condition;Quality.Set(item,data);
        }
    }

    internal static bool CraftOne(Cooking.Ticket ticket,DessertPlan plan,out Item output)
    {
        output=null;
        var r=ticket.Recipe;
        var body=ticket.Body;
        if(!body||Online.Client||plan.Recipe!=r||!plan.Valid())return false;
        if(Syrup.Is(r)&&plan.Slots[1].condition<=0)return false;
        var rollback=plan.Slots.Concat(plan.Takes.Select(x=>x.src.Item)).Distinct().Select(x=>new Backup(x)).ToArray();
        var prev=Cooking.Local;
        var remote=Cooking.Remote;
        Cooking.Local=ticket;Cooking.Remote=null;
        try{
            var input=plan.Capture();
            Craft.Register(r);
            Craft.Start(r.result,r.INT,body,out var previous,input);
            try{
                float retained=PotBatch.Yield(body,r.INT);
                if(IsCone(r.result.id))retained=Math.Min(retained,ticket.Portions*.5f);
                if(retained>0){
                    var obj=Utils.Create(r.result.id,body.transform.position,0f);
                    if(!obj||!obj.TryGetComponent<Item>(out output))throw new InvalidOperationException("Missing dessert item");
                    output.condition=retained;
                    if(IsBowl(output.id)){
                        var w=output.GetComponent<WaterContainerItem>();
                        w.stack=new List<LiquidStack>{new LiquidStack(Slush(output.id),300*retained)};
                        w.UpdateCondition();
                    }
                    DessertIcons.UpdateCone(output);
                }
                plan.Spend();
                if(output){body.AutoPickUpItem(output);Online.Changed(output);}
                if(Syrup.Is(r)){
                    // Destruction is deferred to the end of the frame. Mark the
                    // flour consumed before another request can match it.
                    plan.Slots[1].condition=0;
                    body.DropItem(plan.Slots[1]);
                    UnityEngine.Object.Destroy(plan.Slots[1].gameObject);
                }
            }finally{Craft.End(previous);}
        }catch(Exception ex){
            if(output)UnityEngine.Object.Destroy(output.gameObject);
            foreach(var b in rollback)b.Restore();
            Plugin.Log.LogError("Dessert transaction reverted: "+ex);
            return false;
        }finally{Cooking.Local=prev;Cooking.Remote=remote;}
        try{
            if(Reward!=null)Reward(body,r);
            else LocalReward(body,r);
        }catch(Exception ex){Plugin.Log.LogWarning("Dessert reward unavailable: "+ex.Message);}
        return true;
    }
    internal static void LocalReward(Body body,Recipe recipe)
    {
        if(!recipe.hasMadeBefore){
            recipe.hasMadeBefore=true;body.happiness+=1f;body.skills.AddExp(2,10);
        }
        Sound.Play("combine",body.transform.position);
    }

    static System.Reflection.FieldInfo amountIndex;
    delegate bool ReadPin(RecipeItem ingredient,out Item choice,out string id);
    static Func<bool> hasPins,bulkRunning;
    static ReadPin readPin;
    static object availableStatus,missingStatus,autoStatus;
    static Func<string,bool> moduleEnabled;
    internal static Recipe AutoPancake(Body body)
    {
        if(moduleEnabled?.Invoke("qol_craft_bulk")!=true)return null;
        return PancakeRecipe(body);
    }
    internal static Recipe PancakeRecipe(Body body)
    {
        var r=Recipes.recipes?.FirstOrDefault(Syrup.Is);
        return r!=null&&DessertPlan.Handles(r)&&CanAttempt(body,r)?r:null;
    }
    internal static Item[] Pinned(Recipe recipe)
    {
        if(readPin==null || hasPins?.Invoke()!=true || recipe?.items==null)return null;
        Item[] selected=null;
        for(int i=0;i<recipe.items.Count;i++){
            if(!readPin(recipe.items[i],out var item,out _)||!item||item.favourited)continue;
            selected??=new Item[recipe.items.Count];
            selected[i]=item;
        }
        return selected;
    }
    // QoL's preview otherwise matches a single virtual bottle even when the
    // click and quantity controls already use the split-container projection.
    static bool InspectQoL(Recipe __0,System.Collections.IList __3,List<Item> __4)
    {
        if(!DessertPlan.Handles(__0)||!PlayerCamera.main||!PlayerCamera.main.body)return true;
        var plan=Pantry.Nearby(PlayerCamera.main.body).Plan(__0);
        __3.Clear();__4.Clear();
        foreach(var item in plan.Slots){
            __3.Add(item?availableStatus:plan.Prepared!=null&&__4.Count==2?autoStatus:missingStatus);
            __4.Add(item);
        }
        return false;
    }
    internal static void QoL()
    {
        var q=AccessTools.TypeByName("QoL_Unknown.CraftingModule");
        var planner=AccessTools.TypeByName("QoL_Unknown.CraftPlanner");
        if(q==null||planner==null)return;
        amountIndex=AccessTools.Field(q,"selectedAmountRecipeIndex");
        void Patch(Type t,string name,string hook){
            var m=AccessTools.Method(t,name);
            if(m!=null)Plugin.H.Patch(m,prefix:Plugin.Hook(typeof(DessertOrder),hook));
        }
        var pins=AccessTools.TypeByName("QoL_Unknown.CraftIngredientPins");
        var runner=AccessTools.TypeByName("QoL_Unknown.CraftRunner");
        var status=AccessTools.TypeByName("QoL_Unknown.CraftIngredientStatus");
        if(pins!=null && AccessTools.Method(pins,"TryGet",new[]{typeof(RecipeItem),typeof(Item).MakeByRefType(),typeof(string).MakeByRefType()}) is { } get &&
            AccessTools.PropertyGetter(pins,"Active") is { } active){
            hasPins=(Func<bool>)active.CreateDelegate(typeof(Func<bool>));
            readPin=(ReadPin)get.CreateDelegate(typeof(ReadPin));
        }
        if(runner!=null&&AccessTools.PropertyGetter(runner,"IsMultiplayerCraftRunning") is { } busy)
            bulkRunning=(Func<bool>)busy.CreateDelegate(typeof(Func<bool>));
        if(status?.IsEnum==true&&Enum.IsDefined(status,"Available")&&Enum.IsDefined(status,"Missing")){
            var modules=AccessTools.TypeByName("QoL_Unknown.QoLModuleManager");
            if(Enum.IsDefined(status,"AutoCraftable")&&modules!=null&&
                AccessTools.Method(modules,"IsEnabled",new[]{typeof(string)}) is { } enabled){
                moduleEnabled=(Func<string,bool>)enabled.CreateDelegate(typeof(Func<string,bool>));
                autoStatus=Enum.Parse(status,"AutoCraftable");
            }
            availableStatus=Enum.Parse(status,"Available");missingStatus=Enum.Parse(status,"Missing");
            Patch(planner,"InspectIngredients",nameof(InspectQoL));
        }
        Patch(q,"HandleCraftClick",nameof(Route));
        Patch(planner,"IsCraftable",nameof(Available));
        Patch(planner,"MaxCraftable",nameof(Maximum));
    }
    static bool Route(PlayerCamera __0,ref bool __result)
    {
        if(bulkRunning?.Invoke()==true||!__0||Recipes.recipes==null||__0.selectedRecipe<0||__0.selectedRecipe>=Recipes.recipes.Count||
            !DessertPlan.Handles(Recipes.recipes[__0.selectedRecipe]))return true;
        __result=true;return false;
    }
    static bool Available(Recipe __0,ref bool __result)
    {
        if(!DessertPlan.Handles(__0))return true;
        __result=__0.GetItemsForRecipe()!=null;return false;
    }
    static bool Maximum(Recipe __0,ref int __result)
    {
        if(!DessertPlan.Handles(__0)||!PlayerCamera.main||!PlayerCamera.main.body)return true;
        __result=Pantry.Nearby(PlayerCamera.main.body).Max(__0);return false;
    }
}
