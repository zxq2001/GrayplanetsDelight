using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

internal enum HandMode { Pair, Supported, Solo }
internal enum ArmEnd { Hand, Forearm, UpperArm, Missing }

internal readonly struct CookArm
{
    internal readonly ArmEnd End;
    internal readonly bool Prosthetic;
    internal bool MissingHand=>End!=ArmEnd.Hand;
    internal CookArm(Body body,int slot)
    {
        End=ArmEnd.Missing;
        Prosthetic=false;
        for(int i=0;i<3;i++){
            var limb=body.limbs[(slot==0?5:8)-i];
            if(!limb || limb.dismembered)continue;
            End=(ArmEnd)i;
            Prosthetic=limb.prostheticInfo.hasProsthetic;
            break;
        }
    }
}

// One snapshot per craft. An equipped prosthesis has the same pose and response as a hand.
internal sealed class CookingHands
{
    internal readonly CookArm Main,Support;
    internal readonly int Side;
    internal readonly bool Show;
    internal readonly float Penalty;
    internal bool BothMissing=>Main.MissingHand&&Support.MissingHand;
    internal bool OneHand=>Main.MissingHand!=Support.MissingHand;
    internal int RemainingSide=>Main.MissingHand?-Side:Side;
    internal int BarSide=>OneHand?RemainingSide:0;
    internal float DoughResistance=>1+Penalty*(OneHand?.20f:BothMissing?.35f:0);
    internal float SupportPenalty=>Support.MissingHand?Penalty*(BothMissing?.85f:1):0;
    internal bool SupportStump=>Show&&Support.MissingHand;
    internal float MainPenalty=>Main.MissingHand?Penalty:0;
    internal bool Stump=>Show&&Main.MissingHand;
    internal bool PairStump=>Show&&BothMissing;
    internal CookingHands(Body owner)
    {
        int slot=owner.handSlot==0?0:1;
        Side=slot==0?1:-1;
        Main=new CookArm(owner,slot);
        Support=new CookArm(owner,1-slot);
        Show=Plugin.LimbVisuals.Value;
        Penalty=Plugin.LimbPenalties.Value?Plugin.LimbMultiplier.Value:0;
    }
    internal readonly struct Motion
    {
        internal readonly float Inertia,Speed,Shake;
        internal Motion(float factor,float inertia,float speed,float shake=0){
            Inertia=1+(inertia-1)*factor;
            Speed=1+(speed-1)*factor;
            Shake=shake*factor;
        }
    }
    internal Motion Response(HandMode mode,bool stirring,bool bar,float milk,bool pressing=false)
    {
        if(bar && BothMissing && mode==HandMode.Pair && pressing)return new Motion(Penalty,1.35f,.85f);
        if(mode==HandMode.Pair){
            if(OneHand)return new Motion(Penalty,1.35f,.95f);
            return new Motion(BothMissing?Penalty:0,1.7f,.75f);
        }
        if(bar)return new Motion(BothMissing?Penalty:0,1.2f,.9f);
        float k=Main.MissingHand?Penalty:0;
        if(mode==HandMode.Supported){
            if(stirring)return new Motion(k,1.4f,.8f);
            return BothMissing?new Motion(k,1.4f,.85f,.85f):new Motion(k,1.25f,.9f,1);
        }
        return milk>=0?new Motion(k,1.1f+.4f*milk,1):new Motion(k,1.35f,.85f);
    }
}

// Keep the native spring, pain jitter and target limits. Modify only the incremental
// response, then integrate the adjusted velocity once before the recipe samples it.
[HarmonyPatch(typeof(MinigameBase),nameof(MinigameBase.UpdateHandPhysics))]
internal static class CookingSpring
{
    static void Prefix(MinigameBase __instance,out Vector2 __state)=>__state=__instance.handVelocity;
    static void Postfix(MinigameBase __instance,Vector2 __state)
    {
        if(__instance.currentMinigame is ZzzCookingMinigame cook)
            cook.ApplyMotion(__state,1f/MinigameBase.PHYSICS_UPDATE_RATE);
    }
}
