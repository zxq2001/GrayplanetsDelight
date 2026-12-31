using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace GrayplanetsDelight;

// Reliable retries use the same request number and the same ordered portions.
// Mark it claimed before touching inventory, including failed and partial orders.
internal sealed class DessertReceipt
{
    long last;
    string reply;
    internal string Once(long id,int key,Func<string> action)
    {
        if(id<=0 || (id>>32)!=key || id<last)return "cold.invalid";
        if(id==last)return reply;
        last=id;
        reply="cold.invalid";
        try{reply=action();}
        catch(Exception ex){Plugin.Log.LogWarning("Dessert request rejected: "+ex.Message);}
        return reply;
    }

    // Encode only participants, retaining the client's source order. Amounts
    // describe the preview. The host constructs the actual plan independently.
    internal static JArray Pack(DessertPlan plan,Func<Item,int> reference)
    {
        var used=new HashSet<Item>(plan.Slots);
        foreach(var take in plan.Takes)used.Add(take.src.Item);
        if(plan.Bake){
            var batter=plan.Prepared.Batter;
            used.UnionWith(batter.Slots);
            foreach(var take in batter.Takes)used.Add(take.src.Item);
        }
        var items=plan.SourceOrder.Where(used.Contains).ToList();
        var refs=new JArray();
        foreach(var item in items)refs.Add(reference(item));
        var row=new JArray(refs,Shape(plan,items));
        // A third field denotes an automatic wrapper. Only its first use has
        // ingredients. Later portions refer to the very same host-made item.
        if(plan.Prepared!=null)row.Add(plan.Bake?Shape(plan.Prepared.Batter,items):JValue.CreateNull());
        return row;
    }
    static JArray Shape(DessertPlan plan,List<Item> items)
    {
        var shape=new JArray();
        foreach(var s in plan.Slots)shape.Add(items.IndexOf(s));
        foreach(var (src,ml) in plan.Takes)
            shape.Add(new JArray(items.IndexOf(src.Item),src.Id,(int)Math.Round(ml*100)));
        return shape;
    }
    internal static string Settle(Cooking.Ticket ticket,JArray batch,Func<int,Item> resolve)
    {
        if(batch==null || batch.Count<1 || batch.Count>99 || !DessertPlan.Handles(ticket.Recipe))return "cold.invalid";
        string notice=null;
        DessertPlan.Pancake pending=null;
        int slices=0;
        foreach(var portion in batch){
            if(portion is not JArray row || (row.Count!=2&&row.Count!=3) || row[0] is not JArray ids ||
                ids.Count<(row.Count==3?1:2) || ids.Count>256 ||
                row[1] is not JArray shape || !DessertOrder.CanAttempt(ticket.Body,ticket.Recipe))return "cold.invalid";
            Recipe pancake=null;
            if(row.Count==3){
                // QoL can be local to the guest. The host still requires the
                // actual vanilla recipe, sufficient INT and all the ingredients.
                if(!Desserts.IsCone(ticket.Recipe.result.id)||(pancake=DessertOrder.PancakeRecipe(ticket.Body))==null||
                    (slices==0?row[2] is not JArray:row[2].Type!=JTokenType.Null))return "cold.invalid";
            }
            var items=new List<Item>();
            var available=Freezer.Reach(ticket.Body);
            foreach(var token in ids){
                if(token.Type!=JTokenType.Integer)return "cold.invalid";
                var item=resolve((int)token);
                if(!item || !available.Contains(item) || items.Contains(item))return "cold.invalid";
                items.Add(item);
            }
            var carried=ticket.Body.GetAllItemsThorough();
            Pantry Inventory()=>new(items,carried){AutoRecipe=pancake,Pending=pending,Slices=slices};
            var inventory=Inventory();
            var plan=inventory.Plan(ticket.Recipe,Array.Empty<Item>());
            bool Matches()=>plan.Ready&&JToken.DeepEquals(Shape(plan,items),shape)&&
                (pancake==null || plan.Prepared!=null&&(!plan.Bake||JToken.DeepEquals(Shape(plan.Prepared.Batter,items),row[2])));
            if(!Matches()){
                // Reapply the client's QoL choices as preferences only. Rebuild
                // quantities from live host state and validate the entire shape.
                int n=ticket.Recipe.items.Count;
                if(shape.Count<n)return "cold.invalid";
                var preferred=new Item[n];
                for(int i=0;i<n;i++){
                    if(shape[i].Type!=JTokenType.Integer)return "cold.invalid";
                    int source=(int)shape[i];
                    if(source==-1&&i==2&&pancake!=null)continue;
                    if(source<0||source>=items.Count)return "cold.invalid";
                    preferred[i]=items[source];
                }
                inventory=Inventory();
                plan=inventory.Plan(ticket.Recipe,preferred);
                if(!Matches())return "cold.invalid";
            }
            var current=new DessertOrder();current.Plans.Add(plan);
            var result=current.Commit(ticket);
            if(result=="cold.invalid"||result=="craft.empty"&&plan.Bake&&!plan.Prepared.Result)return result;
            pending=inventory.Pending;slices=inventory.Slices;
            notice=result??notice;
        }
        return notice;
    }
}
