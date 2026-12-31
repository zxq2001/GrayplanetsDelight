using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GrayplanetsDelight.Desserts;

namespace GrayplanetsDelight;

// A private inventory projection shared by preview, the QoL quantity selector and settlement.
// Each component has one remaining balance, even when a bottle fills two recipe slots.
internal sealed class Pantry
{
    internal sealed class Source
    {
        internal Item Item;
        internal string Id;
        internal float Left,Water,Sugar;
    }
    internal readonly List<Item> Items=new();
    internal readonly List<Source> Fluids=new();
    internal readonly Dictionary<Item,float> Remaining=new();
    internal readonly HashSet<Item> Carried=new();
    internal Pantry(IEnumerable<Item> items,IEnumerable<Item> carried=null)
    {
        if(carried!=null)Carried.UnionWith(carried);
        foreach(var i in items){
            if(!i||i.favourited||Remaining.ContainsKey(i) || (i.Stats.destroyAtZeroCondition&&i.condition<=0))continue;
            Items.Add(i);Remaining[i]=i.id==Machine?Freezer.Power(i):i.condition;
            if(FreezerPort.Busy(i))continue;
            if(i.TryGetComponent<WaterContainerItem>(out var w)&&w.stack!=null){
                foreach(var row in w.stack){
                    if(row.amount<=0||!Liquids.Registry.TryGetValue(row.liquidId,out var l))continue;
                    Fluids.Add(new Source{Item=i,Id=row.liquidId,Left=row.amount,
                        Water=l.qualities?.FirstOrDefault(q=>q.id=="water")?.amount??0,
                        Sugar=Syrup.Points.TryGetValue(row.liquidId,out int points)?points/100f:0});
                }
            }
        }
    }
    // A freshly made pancake is a projection until the cone game completes.
    // Four portions share one real result, including its rolled quality.
    internal Recipe AutoRecipe;
    internal DessertPlan.Pancake Pending;
    internal int Slices;
    internal static Pantry Nearby(Body b)=>new(Freezer.Reach(b),b.GetAllItemsThorough()){
        AutoRecipe=DessertOrder.AutoPancake(b)
    };
    internal DessertPlan Plan(Recipe recipe,Item[] choices=null)=>new(this,recipe,choices??DessertOrder.Pinned(recipe));
    internal int Max(Recipe recipe,int limit=99)
    {
        int n=0;
        while(n<limit&&Plan(recipe).Ready)n++;
        return n;
    }
}

internal sealed class DessertPlan
{
    internal readonly Recipe Recipe;
    internal readonly List<Item> SourceOrder;
    internal readonly List<Item> Slots;
    internal readonly List<(Pantry.Source src,float ml)> Takes=new();
    internal readonly Item MachineItem,Tool;
    internal readonly float Power,Wear;
    internal Item Wrapper;
    internal float Piece;
    internal sealed class Pancake
    {
        internal DessertPlan Batter;
        internal Item Result;
    }
    internal readonly Pancake Prepared;
    internal readonly bool Bake;
    internal bool Ready=>Prepared!=null ? Slots[0]&&Slots[1]&&Prepared.Batter.Ready : Slots.All(x=>x);
    internal static bool Handles(Recipe r)=>Syrup.Is(r)&&r.items?.Count==4||Desserts.IsRecipe(r);
    readonly Item[] choices;
    Item Choice(int slot)=>choices!=null&&slot<choices.Length?choices[slot]:null;

    internal DessertPlan(Pantry p,Recipe recipe,Item[] choices=null,string reserveCream=null)
    {
        this.choices=choices;
        Recipe=recipe;SourceOrder=p.Items;
        Slots=Enumerable.Repeat<Item>(null,recipe.items.Count).ToList();
        if(Syrup.Is(recipe)){Batter(p,reserveCream);return;}
        var id=recipe.result.id;
        bool cone=IsCone(id);
        var cream=Cream(id);
        Power=ChargeCost(id);
        MachineItem=Slots[0]=p.Items.Where(x=>x.id==Machine && p.Remaining[x]+.00001f>=Power &&
            Freezer.Get(x)?.locked!=true)
            .OrderByDescending(i=>i==Choice(0)).ThenByDescending(p.Carried.Contains)
            .ThenByDescending(i=>p.Fluids.Any(x=>x.Item==i&&x.Id==cream&&x.Left>=100)).FirstOrDefault();
        if(MachineItem)p.Remaining[MachineItem]-=Power;
        Measure(1,p.Fluids.Where(x=>x.Id==cream).OrderByDescending(x=>x.Item==Choice(1)).ThenByDescending(x=>x.Item==MachineItem)
            .ThenByDescending(x=>p.Carried.Contains(x.Item)),100,src=>1);
        if(cone){
            Wrapper=Slots[2]=p.Items.Where(i=>i.id=="pancake"&&p.Remaining[i]>0)
                .OrderByDescending(i=>i==Choice(2)).FirstOrDefault();
            if(Wrapper){Piece=Mathf.Min(.25f,p.Remaining[Wrapper]);p.Remaining[Wrapper]-=Piece;}
            else if(p.AutoRecipe!=null){
                if(p.Slices==0){
                    // Reserve the cone's cream before satisfying the batter's water requirement.
                    var batter=new DessertPlan(p,p.AutoRecipe,reserveCream:cream);
                    if(!batter.Ready)return;
                    Bake=true;
                    p.Pending=new Pancake{Batter=batter};
                    p.Slices=4;
                }
                Prepared=p.Pending;
                p.Slices--;
            }
        }else{
            Measure(2,p.Fluids.Where(x=>x.Id=="water").OrderByDescending(x=>x.Item==Choice(2)),200,src=>1);
            Tool=Slots[3]=recipe.items[3].GetMatchingItem(p.Items.Where(i=>p.Remaining[i]>0).ToList(),new());
            if(Tool){
                var requirement=recipe.items[3].quality;
                Wear=requirement.amount/Item.GetQualityThatMeetsCriteria(requirement,Tool.Stats.qualities).amount;
                p.Remaining[Tool]-=Wear;
            }
        }
    }
    void Measure(int index,IEnumerable<Pantry.Source> sources,float target,Func<Pantry.Source,float> rate)
    {
        double need=target;
        Item first=null;
        foreach(var src in sources){
            double f=rate(src);
            if(f<=0||src.Left<=0)continue;
            float n=(float)Math.Min(src.Left,need/f);
            first??=src.Item;
            src.Left-=n;Takes.Add((src,n));need-=n*f;
            if(need<=.00005){Slots[index]=first;return;}
        }
    }
    void Batter(Pantry p,string reserveCream)
    {
        var excluded=p.Items.Where(i=>p.Remaining[i]<0).ToList();
        Slots[0]=Recipe.items[0].GetMatchingItem(p.Items,excluded);
        Slots[1]=Recipe.items[1].GetMatchingItem(p.Items.Where(i=>p.Remaining[i]>0).ToList(),excluded);
        if(Slots[1])p.Remaining[Slots[1]]=-1;
        if(Slots[0]){
            float f=Item.GetQualityThatMeetsCriteria(Recipe.items[0].quality,Slots[0].Stats.qualities).amount;
            p.Remaining[Slots[0]]-=1/f;
            if(p.Remaining[Slots[0]]<=0&&Slots[0].Stats.destroyAtZeroCondition)p.Remaining[Slots[0]]=-1;
        }
        // Minimize the syrup spent on the water requirement. This also resolves a
        // partially mixed bottle regardless of inventory order.
        var water=p.Fluids.Where(x=>x.Water>0).OrderBy(x=>x.Sugar/x.Water).ThenBy(x=>x.Id==Ice||x.Id==Cocoa);
        if(reserveCream!=null||Choice(2)||Choice(3)){
            // Prefer the requested bottles only when doing so leaves enough
            // syrup. Otherwise undo this projection and use the efficient order.
            // For automatic batter keep this flavor available for later cones.
            // If necessary, fall back to ordinary recipe behavior.
            var preferred=reserveCream!=null ? water.OrderBy(x=>x.Id==reserveCream) :
                water.OrderByDescending(x=>x.Item==Choice(2)).ThenBy(x=>x.Item==Choice(3));
            Measure(2,preferred,100,x=>x.Water);
            if(!Slots[2]||p.Fluids.Sum(x=>(double)x.Left*x.Sugar)<99.99995){
                foreach(var (src,n) in Takes)src.Left+=n;
                Takes.Clear(); Slots[2]=null;
            }
        }
        if(!Slots[2])Measure(2,water,100,x=>x.Water);
        var sugar=p.Fluids.Where(x=>x.Sugar>0&&x.Left>0).GroupBy(x=>x.Id)
            .OrderByDescending(g=>g.Sum(x=>x.Left*x.Sugar)>=99.99999)
            .ThenByDescending(g=>g.First().Sugar).SelectMany(g=>g.OrderByDescending(x=>x.Left));
        Measure(3,Choice(3)?sugar.OrderByDescending(x=>x.Item==Choice(3)):sugar,100,x=>x.Sugar);
    }

    internal CraftIngredients Capture()
    {
        var input=new CraftIngredients(Recipe);
        input.AddSolid(Wrapper?Wrapper:Syrup.Is(Recipe)?Slots[1]:null);
        foreach(var (s,n) in Takes)input.AddLiquid(s.Item,s.Id,n);
        return input;
    }
    internal bool Reachable(List<Item> available)=>Slots.All(i=>available.Contains(i))&&
        Takes.All(x=>available.Contains(x.src.Item));
    internal bool CanBake(List<Item> available)
    {
        var batter=Prepared.Batter;
        if(!Bake||!Ready||!batter.Valid()||!batter.Reachable(available)||!available.Contains(MachineItem)||
            MachineItem.favourited||Takes.Any(t=>!available.Contains(t.src.Item)))return false;
        return MachineReady()&&Enough(Takes.Concat(batter.Takes));
    }
    internal bool Bind()
    {
        if(Prepared==null)return true;
        var result=Prepared.Result;
        if(!result || result.id!="pancake"||result.condition<=0)return false;
        Slots[2]=Wrapper=result;
        Piece=Mathf.Min(.25f,result.condition);
        return true;
    }
    internal bool Valid()
    {
        if(!Ready || Slots.Any(i=>!i||i.favourited||i.Stats.destroyAtZeroCondition&&i.condition<=0))return false;
        if(MachineItem&&!MachineReady())return false;
        if(Wrapper&&Wrapper.condition<=0||Tool&&Tool.condition<=0)return false;
        if(Syrup.Is(Recipe)&&(!Recipe.items[0].GetMatchingItem(new(){Slots[0]},new())||
            !Recipe.items[1].GetMatchingItem(new(){Slots[1]},new())))return false;
        return Enough(Takes);
    }
    bool MachineReady()=>Freezer.Power(MachineItem)+.00001f>=Power&&Freezer.Get(MachineItem)?.locked!=true;
    static bool Enough(IEnumerable<(Pantry.Source src,float ml)> takes)
    {
        foreach(var g in takes.GroupBy(x=>x.src)){
            var s=g.Key;
            if(!s.Item||s.Item.favourited||FreezerPort.Busy(s.Item))return false;
            float have=s.Item.GetComponent<WaterContainerItem>().AmountOf(s.Id);
            if(have+.00005f<g.Sum(x=>x.ml))return false;
        }
        return true;
    }

    internal void Spend()
    {
        // Drain each vessel once. The base game prunes tiny remainders on every drain.
        foreach(var g in Takes.GroupBy(x=>x.src.Item)){
            // The machine has a native container too. Draining it updates
            // remaining progress and traits through LiquidFlow.Prune.
            var w=g.Key.GetComponent<WaterContainerItem>();
            var drain=w.stack.Select(a=>g.Where(x=>x.src.Id==a.liquidId).Sum(x=>x.ml)).ToList();
            Freezer.Drain(w,drain);
        }
        if(Syrup.Is(Recipe))Recipe.items[0].UseItem(Slots[0]);
        if(MachineItem){Freezer.Spend(MachineItem,Power);Online.Changed(MachineItem);}
        if(Wrapper){Wrapper.condition=Mathf.Max(0,Wrapper.condition-Piece);Online.Changed(Wrapper);}
        if(Tool){Tool.condition=Mathf.Max(0,Tool.condition-Wear);Online.Changed(Tool);}
    }
}
