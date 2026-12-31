using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Together;
using UnityEngine;
using Bridge=CUCoreLib.Networking.MultiplayerBridge;

namespace GrayplanetsDelight;

// Together relays client uses to the host and other clients. It deliberately
// excludes the predicting player. Observe who initiated the use so that a
// player being fed by someone else keeps the stock mouth-only animation.
internal static class BiteSync
{
    const string Channel=Plugin.Id+".hostBite";
    [ThreadStatic] static Body sender;
    static long sequence;
    static ConditionalWeakTable<Body,Seen> seen=new();
    sealed class Seen { internal long Last; }

    internal static void Install()
    {
        const string patch="Together.Body_UseItem_MultiplayerPatch:";
        try{
            Plugin.H.Patch(AccessTools.Method(patch+"Server_RequestUseItem"),
                prefix:Plugin.Hook(typeof(BiteSync),nameof(Request)),finalizer:Plugin.Hook(typeof(BiteSync),nameof(End)));
            Plugin.H.Patch(AccessTools.Method(patch+"Client_RequestUseItemRelay"),
                prefix:Plugin.Hook(typeof(BiteSync),nameof(Observe)),finalizer:Plugin.Hook(typeof(BiteSync),nameof(End)));
            Bridge.RegisterClientHandler(Channel,Receive);
        }catch(Exception e){Plugin.Log.LogWarning("Remote meal animations unavailable: "+e.Message);}
    }
    static void Request(knetid __0,out Body __state)
    {
        __state=sender;
        sender=ScavPlayer.GetBodyFromClientId(__0);
    }
    static void Observe(LiteNetLib.Utils.NetDataReader __1,out Body __state)
    {
        __state=sender;
        sender=__1.AvailableBytes>=2?ScavPlayer.GetBodyFromClientId(new knetid(__1.PeekUShort())):null;
    }
    static void End(Body __state)=>sender=__state;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SelfUse(Body b)=>!Net.IsRunning ||
        sender==b && (!PlayerCamera.main || PlayerCamera.main.body!=b);

    // The host never enters RequestUseItem for its own inventory. Send just
    // one visual cue for that path, even when this host hides its own poses.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void HostUse(Meal meal)
    {
        if(!Net.IsRunning || !Net.IsServer || !Bridge.IsAvailable)return;
        try{
            var player=ScavPlayer.GetPlayerFromBody(meal.Owner);
            if(!player || !player.IsLocal || !player.netBody)return;
            var si=meal.Source?NetObjectRegistry.GetSyncInfo(meal.Source):null;
            Color32 color=meal.LiquidColor;
            var row=new JArray(player.netBody.netId.id,++sequence,meal.Id,si?.Id??0,si?.Version??0,
                meal.BeforeSprite.name,meal.AfterSprite?meal.AfterSprite.name:"",meal.Drink,
                meal.FromFill,meal.ToFill,color.r,color.g,color.b,color.a,meal.SoundId??"");
            Bridge.Broadcast(Channel,row);
        }catch(Exception e){Plugin.Trace("Host meal cue skipped: "+e.Message);}
    }

    internal static bool Accept(Body b,long id)
    {
        if(!b || id<=0)return false;
        var entry=seen.GetValue(b,_=>new Seen());
        if(entry.Last>=id)return false;
        entry.Last=id;
        return true;
    }

    static void Receive(JToken data)
    {
        if(!Meal.Enabled || !Online.Client || data is not JArray row || row.Count!=15)return;
        try{
            if(!NetBody.TryGetNetBodyFromId(new knetid((ushort)row[0]),out var nb) ||
               !nb || !nb.body || nb.IsLocal || !Accept(nb.body,(long)row[1]))return;
            var id=(string)row[2];
            if(string.IsNullOrEmpty(id) || id.Length>96 || !Item.GlobalItems.ContainsKey(id))return;
            Item source=null;
            if(NetObjectRegistry.TryGetSyncInfoLive(new knetid((ushort)row[3]),out var si) && si!=null &&
               !si.IsDestroyed && si.Version==(byte)row[4] && si.item && si.item.id==id)source=si.item;
            var prefab=id==CookingPot.Id||Desserts.Product(id)?null:Resources.Load<GameObject>(id);
            var art=source?source.GetComponent<SpriteRenderer>():prefab?prefab.GetComponent<SpriteRenderer>():null;
            var initial=art?art.sprite:id==CookingPot.Id?CookingPot.Icon:DessertIcons.Find(id);
            if(!initial)return;
            Sprite Resolve(string name){
                if(string.IsNullOrEmpty(name))return null;
                if(initial.name==name)return initial;
                if(Desserts.IsCone(id) && (name==id || name==id+"_half"))return DessertIcons.Find(name);
                if(Desserts.IsBowl(id) && (name==id||DessertIcons.ServingName(name)))return DessertIcons.Find(name);
                if(name is "bananabitten" or "geofruitBitten" or "frigiantfruitbitten" or "geigefruitbit")
                    return Resources.Load<Sprite>(name);
                return prefab?prefab.GetComponent<SpriteRenderer>().sprite:initial;
            }
            var vessel=source?source.GetComponent<WaterContainerItem>():prefab?prefab.GetComponent<WaterContainerItem>():null;
            var cue=new Meal{
                Owner=nb.body,Source=source,Id=id,BeforeSprite=Resolve((string)row[5]),AfterSprite=Resolve((string)row[6]),
                Material=art?art.sharedMaterial:WorldGeneration.world.defaultMat,Layer=art?art.gameObject.layer:nb.body.gameObject.layer,
                RestAngle=Item.GetItem(id).slotRotation,Tint=art?art.color:Color.white,Drink=(bool)row[7],
                Mask=Desserts.IsBowl(id)&&DessertIcons.ServingName((string)row[5])?null:
                    vessel?vessel.fillSprite:Desserts.IsBowl(id)?DessertIcons.Find("gpd_bowlfill"):null,
                FromFill=Mathf.Clamp01((float)row[8]),ToFill=Mathf.Clamp01((float)row[9]),
                LiquidColor=new Color32((byte)row[10],(byte)row[11],(byte)row[12],(byte)row[13])
            };
            string sound=(string)row[14];
            if(sound is "eatFlesh" or "eatCrunch" or "drink" or "glass")cue.RemoteSound=sound;
            BitePose.Play(cue);
        }catch(Exception e){Plugin.Trace("Ignoring meal cue: "+e.Message);}
    }
}
