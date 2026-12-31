using System;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Together;
using UnityEngine;
using Bridge=CUCoreLib.Networking.MultiplayerBridge;

namespace GrayplanetsDelight;

// The stock Together stream owns entity creation, battery swaps, condition
// and bottle contents. CUCoreLib carries exact allocations and tank payloads.
internal static class DessertNet
{
    const string Channel=Plugin.Id+".dessert1";
    static MethodInfo reward;
    static JArray pending;
    static Body author;
    static float retry,deadline;
    internal static void Install()
    {
        reward=AccessTools.Method(typeof(CraftCommit),"AcceptRewards");
        DessertOrder.Relay=Order;
        DessertOrder.Reward=Reward;
        Freezer.Send=PumpRequest;
        Bridge.RegisterServerHandler(Channel,Receive);
        Bridge.RegisterClientHandler(Channel,Receipt);
    }
    static void Reward(Body body,Recipe recipe)
    {
        if(!Net.IsRunning){DessertOrder.LocalReward(body,recipe);return;}
        if(!Net.IsServer || !body.TryGetNetBody(out var nb))return;
        if(reward!=null)reward.Invoke(null,new object[]{nb,recipe});
        else if(nb.IsLocal)DessertOrder.LocalReward(body,recipe);
    }
    internal static void Reset(){pending=null;author=null;}
    static bool Submit(JArray msg)
    {
        if(pending!=null || !PlayerCamera.main || !KitchenNetwork.Ready(PlayerCamera.main.body))return false;
        author=PlayerCamera.main.body;
        pending=msg;
        retry=Time.realtimeSinceStartup+1.5f;deadline=retry+7;
        if(Bridge.SendToServer(Channel,msg))return true;
        Reset();return false;
    }
    internal static void Poll(Body body,float now)
    {
        if(pending==null)return;
        if(!body || author!=body){Reset();return;}
        if(now>=deadline){Report("network.timeout");return;}
        if(now>=retry){retry=now+1.5f;Bridge.SendToServer(Channel,pending);}
    }
    static void Receipt(JToken msg)
    {
        if(!Online.Client || pending==null || msg is not JArray row || row.Count!=2 ||
            row[0].Type!=JTokenType.Integer || (long)row[0]!=(long)pending[0])return;
        Report((string)row[1]);
    }
    static void Report(string text)
    {
        int command=(int)pending[1];
        var cam=PlayerCamera.main;
        var machine=command>=0?Resolve((int)pending[2]):null;
        Reset();
        if(command>=0)Freezer.Notify(cam,machine,text);
        else DessertOrder.Report(cam,text);
        if(cam && cam.craftingPanel && cam.craftingPanel.activeSelf)cam.RefreshRecipeList();
    }

    // Low 16 bits are Together's entity id. The generation prevents recycling
    // a dropped bottle into another ingredient between preview and settlement.
    static int Reference(Item i)
    {
        if(!i)return -1;
        var si=NetObjectRegistry.GetSyncInfo(i);
        return si!=null && !si.IsDestroyed ? (int)si.Id | si.Version<<16 : -1;
    }
    static Item Resolve(int value)
    {
        if(value<0 || !NetObjectRegistry.TryGetSyncInfoLive(new knetid((ushort)value),out var si) ||
            si==null || si.IsDestroyed || si.Version!=(value>>16) || !si.item)return null;
        return si.item;
    }
    static string PumpRequest(Item machine,Pump cmd)
    {
        if(pending!=null)return "cold.wait";
        int id=Reference(machine);
        if(id<0)return "cold.missing";
        return Submit(new JArray(KitchenNetwork.NextId(),(int)cmd,id))?"cold.wait":"network.timeout";
    }
    static bool Order(Cooking.Ticket ticket)
    {
        var batch=new JArray();
        foreach(var p in ticket.Order.Plans)batch.Add(DessertReceipt.Pack(p,Reference));
        return Submit(new JArray(KitchenNetwork.NextId(),-1,ticket.Recipe.index,ticket.Recipe.result.id,
            ticket.Score,ticket.Portions,ticket.GameId,(int)ticket.Kind,batch));
    }

    static JToken Receive(uint sender,JToken msg)
    {
        var body=KitchenNetwork.Sender(sender);
        var session=KitchenNetwork.For(body);
        if(session==null || msg is not JArray row || row.Count is not (3 or 9) ||
            row[0].Type!=JTokenType.Integer || row[1].Type!=JTokenType.Integer)return null;
        long id=(long)row[0];
        var result=session.Desserts.Once(id,session.Key,()=>Execute(body,session,row));
        Bridge.SendToClient(sender,Channel,new JArray(id,result));
        return null;
    }
    internal static string Execute(Body body,KitchenNetwork.Session session,JArray row)
    {
        if(!body || !body.conscious)return "cold.invalid";
        int cmd=(int)row[1];
        if(cmd>=(int)Pump.Start && cmd<=(int)Pump.Cancel && row.Count==3){
            var machine=Resolve((int)row[2]);
            if(!machine || machine.id!=Desserts.Machine || !Freezer.Reach(body).Contains(machine))return "cold.missing";
            return Freezer.Apply(machine,(Pump)cmd);
        }
        if(cmd!=-1 || row.Count!=9)return "cold.invalid";
        int index=(int)row[2],score=(int)row[4],amount=(int)row[5];
        if(Recipes.recipes==null || index<0 || index>=Recipes.recipes.Count || score<0 || score>100 ||
            amount<0 || amount>2)return "cold.invalid";
        var r=Recipes.recipes[index];
        if(!DessertPlan.Handles(r) || r.result.id!=(string)row[3] || !DessertOrder.CanAttempt(body,r) ||
            amount!=2 && !Desserts.IsCone(r.result.id))return "cold.invalid";
        var kind=(Accident)(int)row[7];long game=(long)row[6];
        if(game!=0 && ((game>>32)!=session.Key || game<session.Opened || game==session.Opened && r!=session.Recipe ||
            game<=session.LastDessert))return "cold.invalid";
        if(kind!=Accident.None){
            if(kind!=Accident.Pancake || !Syrup.Is(r) || KitchenNetwork.Accept(session,body,game,r,kind)==null)return "cold.invalid";
            score=Math.Min(score,5);
        }
        if(game!=0)session.LastDessert=game;
        if(!Cooking.Enabled(r)||game==0)score=60;
        if(!AccidentSettings.Local.Enabled)amount=2;
        var ticket=new Cooking.Ticket(body,r,score,kind,game){Portions=amount};
        return DessertReceipt.Settle(ticket,row[8] as JArray,Resolve);
    }
}
