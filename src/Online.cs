using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Together;
using Bridge=CUCoreLib.Networking.MultiplayerBridge;

namespace GrayplanetsDelight;

// Keep optional Together types out of fields, signatures and single-player JIT paths.
internal static class Online
{
    const string Channel=Plugin.Id+".v1";
    static readonly HashSet<Item> dirty=new();
    static readonly Dictionary<uint,float> requested=new();
    static readonly Dictionary<ushort,JArray> pending=new();
    static readonly HashSet<Item> replicated=new();
    static float next,refresh;
    static bool connected;
    static Body localBody;
    static long sequence,latest;
    internal static bool Client=>Plugin.Together && IsRemote();
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool IsRemote()=>Net.IsRunning && Net.IsClient;
    internal static void Changed(Item i){if(Plugin.Together && !Client)dirty.Add(i);}
    internal static void Forget(Item i){dirty.Remove(i);replicated.Remove(i);}
    internal static void Install()
    {
        Bridge.RegisterServerHandler(Channel,Snapshot);
        Bridge.RegisterClientHandler(Channel,Receive);
    }
    // Clients may request a snapshot. Only the server supplies item records.
    static JToken Snapshot(uint sender,JToken _)
    {
        if(Client || !Bridge.IsRunning)return null;
        float now=Time.realtimeSinceStartup;
        if(requested.TryGetValue(sender,out float until) && now<until)return null;
        requested[sender]=now+3;
        var rows=new JArray();
        foreach(var item in Quality.Map.Keys)Append(rows,item);
        Bridge.SendToClient(sender,Channel,new JObject{["full"]=true,["seq"]=++sequence,["items"]=rows});
        return null;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool Append(JArray rows,Item item)
    {
        if(!item)return true;
        var si=NetObjectRegistry.GetSyncInfo(item);
        if(si==null || si.IsDestroyed)return false;
        var row=new JArray(si.Id,si.Version,item.id,Storage.Capture(item)??JValue.CreateNull());
        if(item.id==Desserts.Machine && item.battery){
            row.Add(item.battery.batteryType);row.Add(Freezer.Power(item));
        }
        rows.Add(row);
        return true;
    }
    static void Receive(JToken message)
    {
        if(!Client || !(message?["items"] is JArray rows))return;
        // CUCoreLib may split large snapshots into paced chunks. A later delta can arrive first.
        var seq=message.Value<long>("seq");
        if(seq<=latest){refresh=0;return;}
        latest=seq;
        if(message.Value<bool>("full")){
            pending.Clear();
            foreach(var i in replicated)Quality.Map.Remove(i);
            replicated.Clear();
        }
        foreach(var token in rows)
            if(token is JArray row && row.Count is 4 or 6) pending[row[0].Value<ushort>()]=row;
        Resolve();
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Resolve()
    {
        if(pending.Count==0)return;
        var done=new List<ushort>();
        foreach(var pair in pending){
            var r=pair.Value;
            // The id index can be missing after a reconnect even while the item is live.
            if(!NetObjectRegistry.TryGetSyncInfoLive(new knetid(pair.Key),out var si) || si==null ||
                si.IsDestroyed || si.Version!=r[1].Value<byte>() || !si.item || si.item.id!=(string)r[2])continue;
            var item=si.item;
            if(r[3].Type==JTokenType.Null){Quality.Map.Remove(item);replicated.Remove(item);}
            else{
                var p=r[3].ToObject<Payload>();
                if(p!=null && p.Valid(item,false)){
                    if(p.tank!=null && r.Count==6){p.tank.cell=(string)r[4];p.tank.exactCharge=(float)r[5];}
                    if(p.tank!=null && FreezerPort.Busy(item)!=p.tank.running)Freezer.RecipesChanged();
                    Quality.Map[item]=p;replicated.Add(item);
                    if(p.tank!=null)FreezerPort.Mirror(item,p.tank);
                }
            }
            done.Add(pair.Key);
        }
        foreach(var id in done)pending.Remove(id);
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Tick()
    {
        float now=Time.realtimeSinceStartup;
        if(now<next)return;
        next=now+.2f;
        try{
            if(!Net.IsRunning){
                if(connected){
                    foreach(var i in replicated)Quality.Map.Remove(i);
                    KitchenNetwork.Reset();
                }
                connected=false;localBody=null;latest=0;refresh=0;dirty.Clear();pending.Clear();requested.Clear();replicated.Clear();
                return;
            }
            if(!Net.IsConnected || !Bridge.IsAvailable){
                if(connected){
                    KitchenNetwork.Reset();connected=false;localBody=null;
                    foreach(var i in replicated)Quality.Map.Remove(i);
                    replicated.Clear();pending.Clear();latest=0;refresh=0;
                }
                return;
            }
            connected=true;
            if(Net.IsClient){
                Resolve();
                var body=PlayerCamera.main?PlayerCamera.main.body:null;
                KitchenNetwork.Poll(body,now);
                DessertNet.Poll(body,now);
                if(!body)return;
                if(body!=localBody){localBody=body;refresh=0;latest=0;}
                if(now>=refresh)refresh=now+(Bridge.SendToServer(Channel) && latest!=0?25:4);
                return;
            }
            if(dirty.Count==0)return;
            var rows=new JArray();
            var sent=new List<Item>();
            foreach(var item in dirty)if(Append(rows,item))sent.Add(item);
            if(rows.Count==0 || Bridge.Broadcast(Channel,new JObject{["seq"]=++sequence,["items"]=rows}))
                foreach(var i in sent)dirty.Remove(i);
            else next=now+2;
        }catch(Exception e){next=now+5;Plugin.Log.LogWarning("Quality sync deferred: "+e.Message);}
    }
}
