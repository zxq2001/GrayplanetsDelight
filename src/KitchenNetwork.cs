using System;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using Together;
using UnityEngine;
using Bridge=CUCoreLib.Networking.MultiplayerBridge;

namespace GrayplanetsDelight;

// Each host-side session is tied to the actual body resolved by Together.
// Client messages never name a victim, limb, damage amount or yield percentage.
internal static class KitchenNetwork
{
    const string Failure=Plugin.Id+".noProduct";
    const string Policy=Plugin.Id+".rules2",Report=Plugin.Id+".event2";
    internal sealed class Session
    {
        internal readonly int Key=(BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0)&0x3fffffff)+1;
        internal long Last,Opened,LastDessert;
        internal readonly DessertReceipt Desserts=new();
        internal int Side;
        internal Recipe Recipe;
        internal void Begin(Body body,long id,Recipe recipe){
            if((id>>32)!=Key || id<=Last || id<=Opened || !Cooking.Enabled(recipe))return;
            Opened=id;Recipe=recipe;Side=body.handSlot==0?1:-1;
        }
        internal Cooking.Ticket Result;
    }
    static ConditionalWeakTable<Body,Session> sessions=new();
    static uint nextId;
    internal static long NextId()=>((long)key<<32)|++nextId;
    static Body owner;
    static string request;
    static int key;
    static float retry;
    internal static void Install()
    {
        Bridge.RegisterServerHandler(Policy,SendPolicy);
        Bridge.RegisterClientHandler(Policy,ReceivePolicy);
        Bridge.RegisterServerHandler(Report,ReceiveEvent);
        Bridge.RegisterClientHandler(Failure,ReceiveFailure);
    }
    // Together already shows denials. An accepted recipe can still roll no product.
    internal static void SendFailure(Body body)
    {
        if(!Net.IsRunning || !Net.IsServer || !sessions.TryGetValue(body,out var session))return;
        var player=ScavPlayer.GetPlayerFromBody(body);
        if(player && !player.IsLocal)Bridge.SendToClient(player.playerId.id,Failure,new JValue(session.Key));
    }
    static void ReceiveFailure(JToken value)
    {
        var cam=PlayerCamera.main;
        if(Online.Client && cam && Ready(cam.body) && value?.Type==JTokenType.Integer && (long)value==key)
            cam.DoAlert(L.T("craft.empty"),false);
    }
    internal static void Reset()
    {
        owner=null;request=null;key=0;AccidentSettings.Remote=null;PotBonus.Remote=null;retry=0;
        sessions=new();
        DessertNet.Reset();
    }
    internal static void Poll(Body body,float now)
    {
        if(!body || body!=owner || request==null){
            owner=body;request=body?Guid.NewGuid().ToString("N"):null;
            key=0;AccidentSettings.Remote=null;PotBonus.Remote=null;retry=0;
        }
        if(body && now>=retry){
            retry=now+(key==0?1:15);
            Bridge.SendToServer(Policy,new JArray(request));
        }
    }
    internal static Session For(Body b)=>b&&sessions.TryGetValue(b,out var s)?s:null;
    internal static Body Sender(uint sender)
    {
        if(!Net.IsRunning || !Net.IsServer || sender>ushort.MaxValue ||
           !ScavPlayer.TryGetPlayerAndBodyFromClientId(new knetid((ushort)sender),out var p,out var body) ||
           p.IsLocal || !body)return null;
        return body;
    }
    static JToken SendPolicy(uint sender,JToken msg)
    {
        var body=Sender(sender);
        if(body && msg is JArray row && row.Count==1 && row[0].Type==JTokenType.String &&
           Guid.TryParseExact((string)row[0],"N",out _)){
            var state=sessions.GetValue(body,_=>new Session());
            Bridge.SendToClient(sender,Policy,new JArray(row[0],state.Key,AccidentSettings.Local.Pack(),PotBonus.Local.Pack()));
        }
        return null;
    }
    static void ReceivePolicy(JToken msg)
    {
        if(!Online.Client || !owner || !PlayerCamera.main || PlayerCamera.main.body!=owner ||
           msg is not JArray row || (row.Count!=3 && row.Count!=4) || (string)row[0]!=request ||
           row[1].Type!=JTokenType.Integer || (int)row[1]<=0)return;
        var settings=AccidentSettings.Unpack(row[2]);
        if(settings==null)return;
        PotBonus.Remote=row.Count==4?PotBonus.Unpack(row[3]):null;
        AccidentSettings.Remote=settings;key=(int)row[1];
    }
    internal static bool Ready(Body body)=>owner==body && key!=0 && AccidentSettings.Remote!=null;
    internal static void Send(Body body,long id,Recipe r,Accident kind)
    {
        if(!Ready(body) || !Bridge.SendToServer(Report,new JArray(key,id,r.index,(int)kind)))
            Plugin.Log.LogWarning("Cooking accident could not be sent to the host.");
    }
    static JToken ReceiveEvent(uint sender,JToken msg)
    {
        var body=Sender(sender);
        if(!body || !body.conscious || !sessions.TryGetValue(body,out var state) ||
           msg is not JArray row || row.Count!=4 || row[0].Type!=JTokenType.Integer || (int)row[0]!=state.Key ||
           row[1].Type!=JTokenType.Integer || row[2].Type!=JTokenType.Integer || row[3].Type!=JTokenType.Integer)return null;
        int index=(int)row[2],kind=(int)row[3];
        if(Recipes.recipes==null || index<0 || index>=Recipes.recipes.Count || kind<0 || kind>(int)Accident.Juice)return null;
        if(kind==0)state.Begin(body,(long)row[1],Recipes.recipes[index]);
        else Accept(state,body,(long)row[1],Recipes.recipes[index],(Accident)kind);
        return null;
    }
    internal static Cooking.Ticket Accept(Session state,Body body,long id,Recipe recipe,Accident kind)
    {
        if(id<=0 || (id>>32)!=state.Key || id<state.Last || !Cooking.Enabled(recipe) || !AccidentSettings.Local.Matches(kind,recipe))return null;
        if(id==state.Last){
            var last=state.Result;
            return last!=null && last.Body==body && last.Recipe==recipe && last.Kind==kind?last:null;
        }
        if(id<state.Opened || id==state.Opened && state.Recipe!=recipe)return null;
        state.Last=id;
        state.Result=null;
        KitchenInjury.Apply(body,kind,state.Opened==id?state.Side:body.handSlot==0?1:-1);
        if(!KitchenInjury.Cancel(kind))
            state.Result=new Cooking.Ticket(body,recipe,KitchenInjury.Spill(kind)?0:5,kind,id);
        return state.Result;
    }
    internal static Cooking.Ticket Resolve(Body body,long id,Recipe r,Accident kind)
    {
        if(!body || !body.conscious || !sessions.TryGetValue(body,out var state))return null;
        return Accept(state,body,id,r,kind);
    }
}
