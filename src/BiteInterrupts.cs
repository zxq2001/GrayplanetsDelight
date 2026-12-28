using HarmonyLib;
using UnityEngine;

namespace GrayplanetsDelight;

internal sealed partial class BitePose
{
    static readonly int Swing=Animator.StringToHash("ArmsSwing");
    static readonly int Nap=Animator.StringToHash("ArmsLayDown");
    static readonly int AltNap=Animator.StringToHash("ArmsLayDownAlt");
    static readonly int SelfHarm=Animator.StringToHash("ArmsGunSuicide");
    static bool Shared(int hash)=>hash==Swing || hash==Nap || hash==AltNap || hash==SelfHarm;

    static bool Blocked(Body b,int hand)
    {
        if(!b.conscious || !b.standing || b.sleeping || b.exercising || b.currentClimbable ||
           b.attackCooldown>0 || b.vomiter && b.vomiter.badLookAmount>0)return true;
        var cam=PlayerCamera.main;
        if(cam && cam.body==b && (MinigameBase.main && MinigameBase.main.currentMinigame ||
           b.handSlot==hand && cam.timeHeldThrow>0 && b.HoldingItem(hand)))return true;
        var arms=b.armsAnimator;
        if(arms && arms.isActiveAndEnabled && arms.isInitialized && arms.layerCount>0){
            if(Shared(arms.GetCurrentAnimatorStateInfo(0).shortNameHash) ||
               arms.IsInTransition(0) && Shared(arms.GetNextAnimatorStateInfo(0).shortNameHash))return true;
        }
        return false;
    }

    internal static void Interrupt(Body b)
    {
        if(b && b.TryGetComponent<BitePose>(out var pose) && pose.enabled)pose.enabled=false;
    }

    internal static void UsedTool(Body b,Item item)
    {
        if(b && item && b.TryGetComponent<BitePose>(out var pose) && pose.enabled && pose.carried==item)
            pose.enabled=false;
    }
}

// No input hooks, action delays or replacement animations on the game's Animator.
[HarmonyPatch]
internal static class BiteInterrupts
{
    [HarmonyPatch(typeof(Body),nameof(Body.Attack)),HarmonyPostfix]
    static void Swing(Body __instance,bool __result)
    {
        if(__result || __instance.attackCooldown>0)BitePose.Interrupt(__instance);
    }

    [HarmonyPatch(typeof(Body),nameof(Body.ThrowItem)),HarmonyPrefix]
    static void Throw(Body __instance)
    {
        if(__instance.HoldingItem(__instance.handSlot))BitePose.Interrupt(__instance);
    }

    [HarmonyPatch(typeof(Body),nameof(Body.Ragdoll)),HarmonyPrefix]
    static void Fall(Body __instance)=>BitePose.Interrupt(__instance);

    [HarmonyPatch(typeof(GunScript),nameof(GunScript.Fire)),HarmonyPrefix]
    static void Shoot(GunScript __instance)=>BitePose.UsedTool(__instance.GetComponentInParent<Body>(),__instance.GetComponent<Item>());

    [HarmonyPatch(typeof(Vomiter),nameof(Vomiter.Vomit)),HarmonyPrefix]
    static void Vomit(Vomiter __instance)=>BitePose.Interrupt(__instance.GetComponent<Body>());

    [HarmonyPatch(typeof(Vomiter),nameof(Vomiter.VomitBlood)),HarmonyPrefix]
    static void Blood(Vomiter __instance)=>BitePose.Interrupt(__instance.GetComponent<Body>());

    [HarmonyPatch(typeof(MinigameBase),nameof(MinigameBase.StartMinigame)),HarmonyPostfix]
    static void StartGame(MinigameBase __instance)
    {
        if(__instance.currentMinigame && PlayerCamera.main)BitePose.Interrupt(PlayerCamera.main.body);
    }
}
