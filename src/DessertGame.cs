using UnityEngine;
using static UnityEngine.Mathf;

namespace GrayplanetsDelight;

internal sealed partial class ZzzCookingMinigame
{
    internal SoftServe cream;
    internal CrushedIce iceGame;
    AudioSource crushing,dispenser;
    int stepClip;
    float crackDelay;
    static readonly int[] grains={4,6,9};
    static AudioSource Cue(string name,float volume,float pitch=1)=>
        Sound.Play(name,Vector2.zero,true,false,null,volume,pitch,true,false);
    static void Quiet(ref AudioSource source){
        if(source)source.Stop();
        source=null;
    }
    static void StepSound(int id,float volume,out AudioSource effect)
    {
        var clip=Resources.Load<AudioClip>("Sounds/footstep/Ice/"+id);
        if(!clip && WorldGeneration.world && WorldGeneration.world.footstepDict?.TryGetValue("Ice",out var choices)==true && choices.Length>0)
            clip=choices[rng.Next(choices.Length)];
        effect=clip?Sound.Play(clip,Vector2.zero,true,true,null,volume,1,true,false):null;
    }
    void BeginCold()
    {
        if(Desserts.IsCone(recipe.result.id))cream=new SoftServe(Craft.HasBlueprint(recipe),Hands.BothMissing?Hands.Penalty:0);
        if(!Desserts.IsBowl(recipe.result.id))return;
        var tool=Order?.Plans[0].Tool?.id??"wrench";
        int group=tool switch{"wrench" or "makeshiftwrench"=>0,"stick" or "scraptube" or "titaniumrod" or "wooddiggingtool"=>1,_=>2};
        iceGame=new CrushedIce(rng,group,Hands.Support.MissingHand?Hands.Penalty:0,Hands.BothMissing);
        iceGame.Impact=hit=>{
            Quiet(ref crushing);
            if(!hit)return;
            Cue("boneHit",.40f,group==1?.9f:1.03f);
            crackDelay=.045f;
        };
        iceGame.Grind=()=>{
            Quiet(ref crushing);
            StepSound(grains[stepClip++%3],.25f,out crushing);
        };
        iceGame.Stop=()=>Quiet(ref crushing);
    }
    void StopCold(){Quiet(ref crushing);Quiet(ref dispenser);}
    void ConePhysics()
    {
        if(cream.Finish>0)return;
        // Use the same hand and velocity that MinigameBase.UpdateHandPhysics just
        // stepped, as in CargoMinigame. Only constrain contact with the spout
        // and the playfield. Drop the component pushing into a hard stop.
        var rim=KitchenView.LocalCold(game.handPos)-Vector2.up*SoftServe.GripDepth;
        var bounded=cream.Constrain(rim);
        if(rim.x!=bounded.x)game.handVelocity.x=0;
        if(rim.y!=bounded.y)game.handVelocity.y=0;
        if(rim!=bounded)game.handPos=KitchenView.Cold(bounded.x,bounded.y+SoftServe.GripDepth);
    }
    void ColdStep(float dt)
    {
        dt=Min(.085f,dt);
        bool held=ready&&game.handClicking;
        var p=KitchenView.LocalCold(game.handPos);
        if(cream!=null){
            bool sliding=cream.Slip>0,cut=cream.Finish>0;
            cream.Move(p-Vector2.up*SoftServe.GripDepth,held,dt,settings?.Enabled!=false);
            if(cream.Pouring){
                if(!dispenser || !dispenser.isPlaying)dispenser=Cue("waterpour",.13f,.79f);
            }else Quiet(ref dispenser);
            if(!sliding&&cream.Slip>0)Cue("eatFlesh",.35f,.75f);
            if(!cut && cream.Finish>0 && cream.Peak>=15)Cue("switch",.11f,1.28f);
            view.Swirl(cream);score=cream.Score;Portions=cream.Portions;
            finished=cream.Done;
        }else{
            if(crackDelay>0 && (crackDelay-=dt)<=0){
                Cue("glass",.48f);StepSound(rng.Next(2)==0?3:5,.3f,out _);
            }
            // Use raw displacement only to distinguish a tap from a drag. Impacts
            // follow the visible hand, including pain, inertia and limb effects.
            var raw=(Vector2)Input.mousePosition/(Max(.01f,PlayerCamera.uiScale)*1.36f);
            float prev=iceGame.Finish;
            iceGame.Move(p-new Vector2(0,314),raw,held,dt);
            if(prev<.72f&&iceGame.Finish>=.72f)dispenser=Cue("waterpour",.22f,1.12f);
            view.Crush(iceGame);score=iceGame.Score;finished=iceGame.Done;
        }
    }
}
