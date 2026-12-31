using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using static GrayplanetsDelight.Desserts;
namespace GrayplanetsDelight;

// The vanilla BatteryItem owns condition. Keeping the tank separate prevents
// automatic filling, battery swaps and crafting UI from rewriting each other.
internal sealed class Reservoir
{
    public float[] ml=new float[4];
    public Batch[] quality=new Batch[4];
    // Keep the original four slots for old saves and dessert recipes. Other
    // liquids share the same capacity, but never contribute to freezing time.
    internal struct Liquid
    {
        public float ml;
        public Batch quality;
    }
    [Newtonsoft.Json.JsonProperty(NullValueHandling=Newtonsoft.Json.NullValueHandling.Ignore)]
    public Dictionary<string,Liquid> other;
    public double seconds;
    // Carry only this frame's float rounding. The battery remains authoritative
    // when a player swaps cells, reloads or another effect changes the charge.
    double remainder;
    internal float exactCharge=-1;
    internal string cell;
    public bool locked,running;
    internal static readonly string[] Ids={Milk,Chocolate,Ice,Cocoa};
    internal float Total=>ml[0]+ml[1]+ml[2]+ml[3]+(other?.Values.Sum(x=>x.ml)??0);
    internal double Duration=>(ml[0]+ml[1])*.06;
    internal bool Valid(bool strict)=> (other==null || other.Count<=Liquids.Registry.Count && other.All(x=>
        FreezerPort.Slot(x.Key)<0 && Liquids.Registry.ContainsKey(x.Key) && x.Value.ml>0 && x.Value.ml<=1000 &&
        (x.Value.quality==null || Plugin.Rules.Valid(x.Value.quality,true,strict)))) &&
       ml?.Length==4 && quality?.Length==4 && ml.All(x=>x>=0&&x<=1000)
        && Total<=1000.001 && seconds>=0 && seconds<=Duration+.0001 && (locked?Duration>0:!running&&seconds==0)
        && quality.All(b=>b==null||Plugin.Rules.Valid(b,true,strict));
    internal Reservoir Copy()=>new(){ml=(float[])ml.Clone(),quality=(Batch[])quality.Clone(),seconds=seconds,
        locked=locked,running=running,other=other==null?null:new Dictionary<string,Liquid>(other)};
    internal Batch QualityOf(string id)
    {
        int k=FreezerPort.Slot(id);
        if(k>=0)return quality[k];
        return id!=null&&other!=null&&other.TryGetValue(id,out var row)?row.quality:null;
    }
    internal void Add(string id,float volume,Batch q)
    {
        int k=FreezerPort.Slot(id);
        if(k>=0){Add(k,volume,q);return;}
        other??=new();
        other.TryGetValue(id,out var row);
        row.quality=Batch.Mix(row.quality,row.ml,q,volume,id);
        row.ml+=volume;
        other[id]=row;
    }
    internal void Drained(WaterContainerItem w)
    {
        double before=Duration;
        for(int k=0;k<4;k++)Take(k,Math.Max(0,ml[k]-w.AmountOf(Ids[k])));
        if(other!=null){
            foreach(string id in other.Keys.ToArray()){
                var row=other[id];
                row.ml=Math.Min(row.ml,w.AmountOf(id));
                if(row.ml>0)other[id]=row;else other.Remove(id);
            }
            if(other.Count==0)other=null;
        }
        // A paused pour removes the same fraction of work as it removes milk.
        // New milk adds time but never gets credit for the old batch.
        if(!locked || running || Duration>=before)return;
        if(Duration<=0)Reset();
        else{seconds*=Duration/before;remainder=0;}
    }
    internal void Add(int k,float volume,Batch q)
    {
        quality[k]=Batch.Mix(quality[k],ml[k],q,volume,Ids[k]);ml[k]+=volume;
    }
    internal void Take(int k,float volume)
    {
        ml[k]=Mathf.Max(0,ml[k]-volume);
        if(ml[k]==0)quality[k]=null;
    }
    internal bool Dilution()
    {
        if(!Plugin.Protect.Value)return false;
        for(int i=0;i<2;i++){
            if(ml[i]<=0||ml[i+2]<=0)continue;
            var a=quality[i];var b=quality[i+2];
            bool Fine(Batch x)=>x!=null&&Plugin.Rules.Rank(Plugin.Rules.Rate(x.v))>=5;
            if((Fine(a)||Fine(b)) && !(a!=null&&b!=null&&a.v.SequenceEqual(b.v)))return true;
        }
        return false;
    }
    internal void Advance(Item machine,float dt)
    {
        if(!running||!(dt>0))return;
        double power=Freezer.Power(machine);
        if(power<=0){running=false;remainder=0;return;}
        power+=remainder;
        double left=Duration-seconds,spent=Math.Min(left,Math.Min(dt,power*3.75));
        seconds+=spent;
        Freezer.Spend(machine,(float)(spent/3.75-remainder));
        remainder=power-spent/3.75-Freezer.Power(machine);
        // Tolerate float charge rounding at a perfectly sized battery boundary.
        if(Duration-seconds<.0005){
            for(int i=0;i<2;i++){
                if(ml[i]>0)Add(i+2,ml[i]*.6f,quality[i]);
                Take(i,ml[i]);
            }
            Reset();
            if(Freezer.Get(machine)==this)Freezer.Save(machine,this);
        }else if(Freezer.Power(machine)<=0)running=false;
    }
    internal void Reset(){running=locked=false;seconds=remainder=0;}
}
internal enum Pump { Start=2,Pause,Cancel }

[HarmonyPatch]
internal static class Freezer
{
    internal static Reservoir Get(Item i)=>Quality.Get(i)?.tank;
    internal static void Save(Item i,Reservoir t)=>Quality.Set(i,new Payload{id=Machine,tank=t});
    internal static float Power(Item item)
    {
        var b=item?item.battery:null;
        if(!b || !b.hasBattery || !(b.maxCharge>0&&b.maxCharge<=100))return 0;
        float charge=Mathf.Clamp01(item.condition)*b.maxCharge;
        // Together rounds the replicated condition to whole percentages.
        // Only refine its display when the current cell and value agree.
        if(Online.Client && Get(item) is {exactCharge:>=0} t && t.cell==b.batteryType &&
            Math.Abs(t.exactCharge-charge)<=b.maxCharge*.00501f)return t.exactCharge;
        return charge;
    }
    internal static void Spend(Item machine,float cost)
    {
        // DrainCharge accepts fractions of a 100-point battery.
        machine.battery.DrainCharge(cost*.01f);
        machine.condition=Mathf.Clamp01(machine.condition);
        if(Power(machine)<.00001f)machine.condition=0;
    }
    internal static List<Item> Reach(Body body)
    {
        var list=body.GetAllItemsThorough();
        var found=new HashSet<Item>(list);
        var pos=body.transform.position;
        foreach(var h in Physics2D.OverlapCircleAll(pos,10,LayerMask.GetMask("Item"))){
            if(h && !h.transform.parent && h.TryGetComponent<Item>(out var item) && found.Add(item) &&
                (item.transform.position-pos).sqrMagnitude<=100 && body.DoPickupCheck(item,true))list.Add(item);
        }
        return list;
    }
    internal static Func<Item,Pump,string> Send;
    internal static void Use(Body body,Item machine)
    {
        var cam=PlayerCamera.main;
        // Together replays item use for observers. Only the initiating player
        // submits a power command, and only the host advances the batch.
        if(!cam || cam.body!=body || !body || !body.conscious || !machine)return;
        var t=Get(machine);
        var action=t?.locked==true && Input.GetKey(KeyBinds.GetBind("expanddesc"))?Pump.Cancel:
            t?.running==true?Pump.Pause:Pump.Start;
        string error=Online.Client?Send?.Invoke(machine,action)??"network.timeout":Apply(machine,action);
        Notify(cam,machine,error);
    }
    internal static void Reject(Item machine)
    {
        var at=machine?machine.transform.position:PlayerCamera.main.transform.position;
        Sound.Play("error",at,false,false,null,1f,1f,false,false);
    }
    internal static void Notify(PlayerCamera cam,Item machine,string error)
    {
        if(!cam || error=="cold.wait")return;
        if(error is "cold.empty" or "cold.battery"){Reject(machine);return;}
        if(error!=null){cam.DoAlert(L.T(error),false);return;}
        Sound.Play("switch",Vector2.zero,true,false,null,.35f);
    }
    internal static string Apply(Item machine,Pump action)
    {
        if(!machine||machine.id!=Machine||Online.Client)return "cold.missing";
        var t=Get(machine)??new Reservoir();
        switch(action){
            case Pump.Pause: t.running=false;break;
            case Pump.Cancel:t.Reset();break;
            case Pump.Start:
                if(t.Duration<=0)return "cold.empty";
                if(Power(machine)<=0)return "cold.battery";
                if(t.Dilution())return "cold.protect";
                t.running=t.locked=true;break;
            default:return "cold.missing";
        }
        Save(machine,t);
        Display(machine);
        RecipesChanged();
        return null;
    }

    // A measured dose must not discard unrelated traces of a mixed drink.
    internal static void Drain(WaterContainerItem w,List<float> amounts)
    {
        for(int i=0;i<w.stack.Count;i++)w.stack[i].amount=Math.Max(0,w.stack[i].amount-amounts[i]);
        w.stack.RemoveAll(q=>q.amount<.00001f);
        w.UpdateCondition();
        LiquidFlow.Prune(w);
        Online.Changed(w.GetComponent<Item>());
    }
    // CUCoreLib initializes empty presets again at Start, possibly after
    // SaveSystem has already populated the real cell on a restored item.
    [HarmonyPatch(typeof(Item),"Start"),HarmonyPrefix]
    static void BeforeStart(Item __instance,out (string type,float max,float condition,bool favorite) __state)
    {
        var b=__instance.id==Machine?__instance.battery:null;
        __state=b&&b.hasBattery?(b.batteryType,b.maxCharge,__instance.condition,b.batteryWasFavourited):default;
    }
    [HarmonyPatch(typeof(Item),"Start"),HarmonyPostfix,HarmonyPriority(Priority.Last),HarmonyAfter("net.cucorelib")]
    static void Started(Item __instance,(string type,float max,float condition,bool favorite) __state)
    {
        var b=__instance.battery;
        if(__state.type!=null && b && !b.hasBattery){
            b.batteryType=__state.type;b.maxCharge=__state.max;
            __instance.condition=__state.condition;b.batteryWasFavourited=__state.favorite;
        }
        if(__instance.id==Machine){
            FreezerPort.Attach(__instance);
            if(!Online.Client && Get(__instance)==null)Save(__instance,new Reservoir());
            Display(__instance);
        }
        DessertIcons.UpdateCone(__instance);
        if(IsBowl(__instance.id))DessertIcons.Bowl(__instance,__instance.GetComponent<WaterContainerItem>());
    }
    // Rebuild an open menu on the next frame, after QoL's per-frame inventory
    // snapshot expires. Avoid refreshing on every network progress update.
    static int refreshFrame=-1;
    internal static void RecipesChanged()
    {
        var cam=PlayerCamera.main;
        if(cam && cam.craftingPanel && cam.craftingPanel.activeSelf && refreshFrame<0)
            refreshFrame=Time.frameCount+1;
    }
    static readonly List<Item> active=new();
    internal static void Tick(float dt)
    {
        if(refreshFrame>=0 && Time.frameCount>=refreshFrame){
            refreshFrame=-1;
            var cam=PlayerCamera.main;
            if(cam && cam.craftingPanel && cam.craftingPanel.activeSelf)cam.RefreshRecipeList();
        }
        if(!(dt>0)||!WorldGeneration.world||!WorldGeneration.world.worldExists||WorldGeneration.world.generatingWorld)return;
        if(PauseHandler.paused && (!Plugin.Together || !CUCoreLib.Networking.MultiplayerBridge.IsRunning))return;
        active.Clear();
        foreach(var pair in Quality.Map)if(pair.Value.tank!=null&&pair.Key)active.Add(pair.Key);
        foreach(var item in active){
            var state=Get(item);
            if(state==null)continue;
            if(state.running&&!Online.Client&&item.gameObject.scene.isLoaded){
                int was=(int)(state.seconds*3);
                state.Advance(item,dt);
                if(!state.running)RecipesChanged();
                if(state.locked && (!state.running||was!=(int)(state.seconds*3)))Online.Changed(item);
                if(!state.locked && PlayerCamera.main && PlayerCamera.main.body &&
                    PlayerCamera.main.body.GetAllItemsThorough().Contains(item))
                    Sound.Play("switch",Vector2.zero,true,false,null,.35f);
            }
            Display(item);
        }
        active.Clear();
    }

    [HarmonyPatch(typeof(BatteryItem),nameof(BatteryItem.LoadBattery)),HarmonyPostfix]
    static void Charged(BatteryItem __instance)
    {
        var i=__instance.GetComponent<Item>();
        if(!i || i.id!=Machine)return;
        if(!Online.Client && __instance.hasBattery)Online.Changed(i);
        Display(i);
    }
    [HarmonyPatch(typeof(BatteryItem),nameof(BatteryItem.UnloadBattery)),HarmonyPostfix]
    static void Removed(BatteryItem __instance)
    {
        var i=__instance.GetComponent<Item>();
        if(!i || i.id!=Machine)return;
        if(!Online.Client && Get(i) is Reservoir t && t.running){t.running=false;Online.Changed(i);RecipesChanged();}
        Display(i);
    }
    [HarmonyPatch(typeof(Item),nameof(Item.totalWeight),MethodType.Getter),HarmonyPostfix]
    static void Weight(Item __instance,ref float __result)
    {
        if(__instance.id==Machine)__result+=(Get(__instance)?.Total??0)/1000;
    }
    // A clock belongs to a physical machine, not its frequently replaced network snapshot.
    internal sealed class LampClock
    {
        double? since;
        bool firstRed=true;
        internal bool Red(bool running,bool paused,double now)
        {
            if(!running){
                since=null;
                firstRed=!paused;
                return paused;
            }
            // Switch away from the steady light immediately on both start and resume.
            since??=now;
            return firstRed ^ (((long)((now-since.Value)*2)&1)!=0);
        }
    }
    static readonly ConditionalWeakTable<Item,LampClock> lamps=new();
    internal static Sprite Lamp(Item i,double now)
    {
        var t=Get(i);
        bool power=Power(i)>0;
        bool red=lamps.GetOrCreateValue(i).Red(power && t?.running==true,t?.locked==true,now);
        return DessertIcons.Find(!power?Machine:red?Machine+"_red":Machine+"_green");
    }
    static Sprite Display(Item i)
    {
        var icon=Lamp(i,Time.unscaledTimeAsDouble);
        if(icon && i.TryGetComponent<SpriteRenderer>(out var art) && art.sprite!=icon)art.sprite=icon;
        return icon;
    }
    [HarmonyPatch(typeof(InvButton),nameof(InvButton.UpdateGraphic)),HarmonyPostfix]
    static void Gauge(InvButton __instance)
    {
        if(!__instance.itemImg.enabled)return;
        var i=__instance.GetItem();
        if(!i || i.id!=Machine || !i.TryGetComponent<WaterContainerItem>(out var w))return;
        // The stock gradient still reads battery condition, as on the gravity bag.
        __instance.itemCond.fillAmount=w.CurrentTotal/w.Capacity;
        __instance.itemImg.sprite=Display(i);
    }
}
