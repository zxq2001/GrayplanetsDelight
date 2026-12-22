using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LiteNetLib.Utils;
using Together;

namespace GrayplanetsDelight;

// 5.5.9 keeps the Attempt object across retries. Bind the score to that exact object,
// never to "the next craft by player X". The receiver still owns validation and spending.
internal static class CookingWire
{
    const ushort Magic=0xD701;
    static readonly ConditionalWeakTable<object,Cooking.Ticket> sent=new();
    static int received=-1;
    static long receivedId;
    static Accident receivedKind;
    static FieldInfo recipe;
    internal static void Install()
    {
        var type=typeof(CraftCommit);
        var send=AccessTools.Method(type,"SendAttempt");
        recipe=AccessTools.Field(send.GetParameters()[0].ParameterType,"recipe");
        HarmonyMethod H(string name)=>Plugin.Hook(typeof(CookingWire),name);
        // HarmonyX still invokes other prefixes after a local cancellation. This one
        // sends SERVER_MinigameEnd even for a null game, so guard it before cleanup.
        Plugin.H.Patch(AccessTools.Method("Together.MinigameBase_EndMinigame_MultiplayerPatch:Prefix"),
            prefix:H(nameof(SharedExit)));
        Plugin.H.Patch(AccessTools.Method(type,"TryClick"),
            prefix:Plugin.Hook(typeof(Cooking),nameof(Cooking.NetworkClick),Priority.Last));
        Plugin.H.Patch(send,transpiler:H(nameof(WritePatch)));
        Plugin.H.Patch(AccessTools.Method(typeof(PlayerCamera_TryCraft_MultiplayerPatch),"Server_PlayerCamera_TryCraft"),
            transpiler:H(nameof(ReadPatch)),finalizer:H(nameof(Clear)));
        Plugin.H.Patch(AccessTools.Method(type,"Commit"),prefix:H(nameof(Bind)),finalizer:H(nameof(Unbind)));
        Plugin.H.Patch(AccessTools.Method(type,"Request"),
            prefix:Plugin.Hook(typeof(Cooking),nameof(Cooking.EnterStep)),
            finalizer:Plugin.Hook(typeof(Cooking),nameof(Cooking.LeaveStep)));
    }
    static bool SharedExit(MinigameBase __0,ref bool __result)
    {
        if(!(__0.currentMinigame is ZzzCookingMinigame))return true;
        __result=true;
        return false;
    }
    static IEnumerable<CodeInstruction> WritePatch(IEnumerable<CodeInstruction> instructions,MethodBase original)
    {
        var index=original.GetMethodBody().LocalVariables.Single(v=>v.LocalType==typeof(NetDataWriter)).LocalIndex;
        int hits=0;
        foreach(var op in instructions){
            yield return op;
            if(op.operand is MethodInfo mi && mi.Name=="PutArray"){
                hits++;
                yield return new CodeInstruction(OpCodes.Ldloc,index);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return CodeInstruction.Call(typeof(CookingWire),nameof(Append));
            }
        }
        if(hits!=1)throw new InvalidOperationException("Unexpected Together craft writer");
    }
    static IEnumerable<CodeInstruction> ReadPatch(IEnumerable<CodeInstruction> instructions)
    {
        int hits=0;
        foreach(var op in instructions){
            yield return op;
            if(op.operand is MethodInfo mi && mi.Name=="GetUShortArray"){
                hits++;
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return CodeInstruction.Call(typeof(CookingWire),nameof(Read));
            }
        }
        if(hits!=1)throw new InvalidOperationException("Unexpected Together craft receiver");
    }
    internal static void Append(NetDataWriter writer,object attempt)
    {
        if(!sent.TryGetValue(attempt,out var ticket)){
            ticket=Cooking.Local;
            if(ticket==null || (ushort)recipe.GetValue(attempt)!=ticket.Recipe.index)return;
            sent.Add(attempt,ticket);
        }
        writer.Put(Magic);
        writer.Put((byte)ticket.Score);
        if(ticket.Kind!=Accident.None){
            writer.Put((byte)ticket.Kind);
            writer.Put(ticket.GameId);
        }
    }
    internal static int Decode(NetDataReader reader)
    {
        receivedKind=Accident.None;receivedId=0;
        if(reader.AvailableBytes is not (3 or 12) || reader.GetUShort()!=Magic)return -1;
        int score=reader.GetByte();
        if(score>100)return -1;
        if(reader.AvailableBytes==0)return score;
        var kind=(Accident)reader.GetByte();
        long id=reader.GetLong();
        if(id<=0 || kind<Accident.Pancake || kind>Accident.Juice ||
           score>(KitchenInjury.Spill(kind)?0:5))return -1;
        receivedKind=kind;receivedId=id;
        return score;
    }
    static void Read(NetDataReader reader)=>received=Decode(reader);
    static void Clear(){received=-1;receivedId=0;receivedKind=Accident.None;}
    static void Bind(NetBody __0,Recipe __3,out Cooking.Ticket __state)
    {
        __state=Cooking.Remote;
        Cooking.Remote=null;
        if(received>=0 && Cooking.Enabled(__3)){
            if(receivedKind==Accident.None)Cooking.Remote=new Cooking.Ticket(__0.body,__3,received);
            else if(KitchenNetwork.Resolve(__0.body,receivedId,__3,receivedKind)!=null)
                Cooking.Remote=new Cooking.Ticket(__0.body,__3,received,receivedKind,receivedId);
        }
        Clear();
    }
    static void Unbind(Cooking.Ticket __state)=>Cooking.Remote=__state;
}
